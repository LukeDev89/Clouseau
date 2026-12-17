using System.Globalization;
using System.Text;
using Quorum.Contracts.Errors;
using Quorum.Contracts.TimeTracking;
using Quorum.Model.People;
using Quorum.Model.Projects;
using Quorum.Model.Boards;
using Quorum.Services.Security;

namespace Quorum.Services.TimeTracking;

/// <summary>A CSV line already split in fields.</summary>
public sealed record CsvLine(int Line, IReadOnlyList<string> Fields);

/// <summary>
/// CSV reader for the hours import: separator ';' or ',' (taken from the first line), double quotes with "" as escape, header optional
/// (a first line starting with "Fecha" or "Date" is skipped), empty lines ignored.
/// </summary>
public static class HoursCsvParser
{
	public const int ColumnCount = 7;

	public static IReadOnlyList<CsvLine> Parse(string content)
	{
		var lines = new List<CsvLine>();
		if (string.IsNullOrWhiteSpace(content))
			return lines;
		var text = content.TrimStart('﻿').Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
		var firstLine = text.Split('\n', 2)[0];
		var separator = firstLine.Count(c => c == ';') >= firstLine.Count(c => c == ',') ? ';' : ',';
		var fields = new List<string>();
		var field = new StringBuilder();
		var inQuotes = false;
		var lineNumber = 1;
		var startLine = 1;
		var i = -1;
		while (++i < text.Length)
		{
			var c = text[i];
			if (inQuotes)
			{
				if (c == '"' && i + 1 < text.Length && text[i + 1] == '"')
				{
					field.Append('"');
					i++;
				}
				else if (c == '"')
				{
					inQuotes = false;
				}
				else
				{
					if (c == '\n')
						lineNumber++;
					field.Append(c);
				}
				continue;
			}
			if (c == '"' && field.Length == 0)
				inQuotes = true;
			else if (c == separator)
			{
				fields.Add(field.ToString().Trim());
				field.Clear();
			}
			else if (c == '\n')
			{
				fields.Add(field.ToString().Trim());
				field.Clear();
				AddLine(lines, startLine, fields);
				fields = [];
				lineNumber++;
				startLine = lineNumber;
			}
			else
				field.Append(c);
		}
		fields.Add(field.ToString().Trim());
		AddLine(lines, startLine, fields);
		if (lines.Count > 0 && lines[0].Fields[0].ToLowerInvariant() is "fecha" or "date")
			lines.RemoveAt(0);
		return lines;
	}

	private static void AddLine(List<CsvLine> lines, int line, List<string> fields)
	{
		if (fields.All(string.IsNullOrWhiteSpace))
			return;
		lines.Add(new CsvLine(line, fields));
	}

	private static readonly string[] DateFormats = ["yyyy-MM-dd", "dd/MM/yyyy", "d/M/yyyy", "dd-MM-yyyy", "d/M/yy"];

	public static bool TryParseDate(string? text, out DateOnly date) =>
		DateOnly.TryParseExact(text?.Trim(), DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
}

/// <summary>CSV import of hours (TimeTracking.Import) with preview: Date;Person(email);Project(code);Task;Activity;Hours;Comment.</summary>
public interface IHoursImportService
{
	/// <summary>Validates every row (format and the same rules as the grid) without saving.</summary>
	Task<ImportResultDto> PreviewAsync(string content, CancellationToken cancellationToken = default);

	/// <summary>Imports the valid rows (adding to the existing cells) and reports the rest.</summary>
	Task<ImportResultDto> ImportAsync(string content, CancellationToken cancellationToken = default);
}

public sealed class HoursImportService(QuorumDbContext db, IVisibilityService visibility, TimeEntryEngine engine, IAuditLogger audit) : IHoursImportService
{
	private sealed record Resolved(ImportRowDto Row, Guid PersonId, TimeRowKey Key);

	public async Task<ImportResultDto> PreviewAsync(string content, CancellationToken cancellationToken = default)
	{
		var (rows, _) = await ResolveAsync(content, cancellationToken);
		return Result(rows, imported: false, 0);
	}

	public async Task<ImportResultDto> ImportAsync(string content, CancellationToken cancellationToken = default)
	{
		var (rows, resolved) = await ResolveAsync(content, cancellationToken);
		var imported = 0;
		var final = rows.ToList();
		foreach (var item in resolved)
		{
			try
			{
				await engine.WriteCellAsync(item.PersonId, item.Key, item.Row.Date!.Value, item.Row.Hours!.Value, item.Row.Comment, add: true, cancellationToken: cancellationToken);
				imported++;
			}
			catch (QuorumException ex)
			{
				var index = final.FindIndex(r => r.Line == item.Row.Line);
				final[index] = item.Row with { Errors = [ex.Code] };
			}
		}
		if (imported > 0)
			await audit.LogAsync("timesheets.import", "TimeEntry", null, new { imported }, cancellationToken);
		return Result(final, imported: true, imported);
	}

	private static ImportResultDto Result(IReadOnlyList<ImportRowDto> rows, bool imported, int count)
	{
		var errors = rows.Count(r => r.Errors.Count > 0);
		return new ImportResultDto(rows.Count, rows.Count - errors, errors, imported, count, rows);
	}

	private async Task<(List<ImportRowDto> Rows, List<Resolved> Valid)> ResolveAsync(string content, CancellationToken cancellationToken)
	{
		var lines = HoursCsvParser.Parse(content);
		if (lines.Count == 0)
			throw new ValidationRuleException(ErrorCodes.Timesheets.ImportEmpty);
		if (lines.Count > 5000)
			throw new ValidationRuleException(ErrorCodes.Validation);

		var scope = await visibility.GetScopeAsync(cancellationToken);
		var emails = lines.Select(l => Field(l, 1).ToLowerInvariant()).Where(e => e.Length > 0).Distinct().ToList();
		var people = await db.Set<Person>().AsNoTracking().Where(p => emails.Contains(p.Email.ToLower()))
			.Select(p => new { p.Id, Email = p.Email.ToLower() }).ToListAsync(cancellationToken);
		var codes = lines.Select(l => Field(l, 2).ToLowerInvariant()).Where(c => c.Length > 0).Distinct().ToList();
		var projects = await db.Set<Project>().AsNoTracking().Where(p => codes.Contains(p.Code.ToLower()))
			.Select(p => new { p.Id, Code = p.Code.ToLower() }).ToListAsync(cancellationToken);
		var projectIds = projects.Select(p => p.Id).ToList();
		var workItems = await db.Set<WorkItem>().AsNoTracking().Where(w => projectIds.Contains(w.ProjectId))
			.Select(w => new { w.Id, w.ProjectId, w.ExternalKey, w.ExternalId, w.Title }).ToListAsync(cancellationToken);
		var activities = await db.Set<ActivityType>().AsNoTracking().Select(a => new { a.Id, a.Name }).ToListAsync(cancellationToken);

		var rows = new List<ImportRowDto>();
		var valid = new List<Resolved>();
		var pendingByDay = new Dictionary<(Guid, DateOnly), decimal>();
		foreach (var line in lines)
		{
			var errors = new List<string>();
			if (line.Fields.Count < 6)
				errors.Add(ErrorCodes.TimesheetImport.Columns);
			var dateText = Field(line, 0);
			DateOnly? date = HoursCsvParser.TryParseDate(dateText, out var d) ? d : null;
			if (date is null)
				errors.Add(ErrorCodes.TimesheetImport.InvalidDate);
			var email = Field(line, 1);
			var person = people.FirstOrDefault(p => p.Email == email.ToLowerInvariant());
			if (person is null)
				errors.Add(ErrorCodes.TimesheetImport.PersonNotFound);
			else if (!scope.Includes(person.Id))
				errors.Add(ErrorCodes.TimesheetImport.PersonNotVisible);
			var code = Field(line, 2);
			// A project outside the user's scope does not exist for them.
			var project = projects.FirstOrDefault(p => p.Code == code.ToLowerInvariant() && scope.SeesProject(p.Id));
			if (project is null)
				errors.Add(ErrorCodes.TimesheetImport.ProjectNotFound);
			var task = Field(line, 3);
			Guid? workItemId = null;
			if (task.Length > 0 && project is not null)
			{
				var wi = workItems.FirstOrDefault(w => w.ProjectId == project.Id && (string.Equals(w.ExternalKey, task, StringComparison.OrdinalIgnoreCase) || string.Equals(w.ExternalId, task, StringComparison.OrdinalIgnoreCase)))
					?? workItems.FirstOrDefault(w => w.ProjectId == project.Id && string.Equals(w.Title, task, StringComparison.OrdinalIgnoreCase));
				if (wi is null)
					errors.Add(ErrorCodes.TimesheetImport.TaskNotFound);
				workItemId = wi?.Id;
			}
			var activityName = Field(line, 4);
			Guid? activityId = null;
			if (activityName.Length > 0)
			{
				activityId = activities.FirstOrDefault(a => string.Equals(a.Name, activityName, StringComparison.OrdinalIgnoreCase))?.Id;
				if (activityId is null)
					errors.Add(ErrorCodes.TimesheetImport.ActivityNotFound);
			}
			decimal? hours = HoursFormat.TryParse(Field(line, 5), out var h) && HoursFormat.IsValid(h) ? h : null;
			if (hours is null)
				errors.Add(ErrorCodes.TimesheetImport.InvalidHours);
			var comment = Field(line, 6);

			var row = new ImportRowDto(line.Line, date, email, code, task.Length > 0 ? task : null, activityName.Length > 0 ? activityName : null, hours,
				comment.Length > 0 ? comment : null, errors);
			if (errors.Count == 0)
			{
				// Same rules as the grid, counting the rows of the file for the same person and day.
				var key = new TimeRowKey { ProjectId = project!.Id, WorkItemId = workItemId, ActivityTypeId = activityId };
				var pending = pendingByDay.GetValueOrDefault((person!.Id, date!.Value));
				try
				{
					await engine.WriteCellAsync(person.Id, key, date.Value, hours!.Value, row.Comment, add: true, dryRun: true, pendingDayHours: pending, cancellationToken: cancellationToken);
					pendingByDay[(person.Id, date.Value)] = pending + hours.Value;
					valid.Add(new Resolved(row, person.Id, key));
				}
				catch (QuorumException ex)
				{
					row = row with { Errors = [ex.Code] };
				}
			}
			rows.Add(row);
		}
		return (rows, valid);
	}

	private static string Field(CsvLine line, int index) => index < line.Fields.Count ? line.Fields[index].Trim() : string.Empty;
}
