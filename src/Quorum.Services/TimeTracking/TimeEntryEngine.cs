using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Quorum.Contracts.Errors;
using Quorum.Contracts.TimeTracking;
using Quorum.Model.TimeTracking;
using Quorum.Model.Projects;
using Quorum.Model.Settings;
using Quorum.Model.Boards;

namespace Quorum.Services.TimeTracking;

/// <summary>Result of writing a cell.</summary>
public sealed record CellWriteResult(WeekCellDto Cell, decimal DayTotal, TimesheetStatus Status);

/// <summary>
/// The only place that writes time entries: every path (grid, fill day, timer, CSV import) goes through <see cref="WriteCellAsync"/>, so the
/// server rules are applied once and the same way. A cell is (person, day, project, work item, activity); several entries of one cell are
/// merged into one.
/// </summary>
public sealed class TimeEntryEngine(
	QuorumDbContext db,
	IWorkCalendar calendar,
	TimeProvider clock,
	ExternalHoursPublishQueue publishQueue,
	IServiceProvider services,
	ILogger<TimeEntryEngine> logger)
{
	private static readonly TimeSpan RetireTimeout = TimeSpan.FromSeconds(5);
	private CompanyProfile? _company;

	public async Task<CompanyProfile> CompanyAsync(CancellationToken cancellationToken = default) =>
		_company ??= await db.Set<CompanyProfile>().AsNoTracking().FirstOrDefaultAsync(cancellationToken) ?? new CompanyProfile();

	public async Task<DateOnly> TodayAsync(CancellationToken cancellationToken = default) =>
		HoursRules.LocalToday(clock.GetUtcNow(), (await CompanyAsync(cancellationToken)).Timezone);

	/// <summary>A month is closed if it has a PeriodClose that was not reopened.</summary>
	public Task<bool> IsPeriodClosedAsync(DateOnly date, CancellationToken cancellationToken = default) =>
		db.Set<PeriodClose>().AnyAsync(p => p.Year == date.Year && p.Month == date.Month && p.ReopenedAt == null, cancellationToken);

	/// <summary>Projects where the person can log hours on <paramref name="date"/>: internal ones, or with an assignment in force.</summary>
	public IQueryable<Project> AllowedProjects(Guid personId, DateOnly date) =>
		db.Set<Project>().AsNoTracking()
			.Where(p => p.Status != ProjectStatus.Closed)
			.Where(p => p.IsInternal || p.Assignments.Any(a => a.PersonId == personId && a.From <= date && (a.To == null || a.To >= date)));

	/// <summary>Week of the person (tracked), created as Draft if it does not exist (not saved).</summary>
	public async Task<Timesheet> GetOrCreateTimesheetAsync(Guid personId, DateOnly weekStart, CancellationToken cancellationToken = default)
	{
		var timesheet = await db.Set<Timesheet>().FirstOrDefaultAsync(t => t.PersonId == personId && t.WeekStart == weekStart, cancellationToken);
		if (timesheet is not null)
			return timesheet;
		timesheet = new Timesheet { PersonId = personId, WeekStart = weekStart, Status = TimesheetStatus.Draft };
		db.Set<Timesheet>().Add(timesheet);
		return timesheet;
	}

	/// <summary>Throws if the owner cannot change the week (submitted, approved and locked) or any of its days is in a closed month.</summary>
	public async Task EnsureWeekEditableAsync(Guid personId, DateOnly weekStart, CancellationToken cancellationToken = default)
	{
		var rules = (await CompanyAsync(cancellationToken)).TimeEntryRules;
		var status = await db.Set<Timesheet>().Where(t => t.PersonId == personId && t.WeekStart == weekStart)
			.Select(t => (TimesheetStatus?)t.Status).FirstOrDefaultAsync(cancellationToken);
		if (!HoursRules.IsWeekEditable(status, rules))
			throw new RuleViolation(ErrorCodes.Timesheets.WeekLocked, 409).ToException();
	}

	/// <summary>Checks that a row can be used by the person (project allowed and open, work item of the project, activity active).</summary>
	public async Task EnsureRowUsableAsync(Guid personId, TimeRowKey key, DateOnly date, CancellationToken cancellationToken = default)
	{
		var project = await db.Set<Project>().AsNoTracking().Where(p => p.Id == key.ProjectId)
			.Select(p => new
			{
				p.Status,
				Allowed = p.IsInternal || p.Assignments.Any(a => a.PersonId == personId && a.From <= date && (a.To == null || a.To >= date)),
			})
			.FirstOrDefaultAsync(cancellationToken) ?? throw new NotFoundException("Project not found.");
		if (project.Status == ProjectStatus.Closed)
			throw new RuleViolation(ErrorCodes.Timesheets.ProjectClosed, 400).ToException();
		if (!project.Allowed)
			throw new RuleViolation(ErrorCodes.Timesheets.ProjectNotAllowed, 403).ToException();
		await EnsureKeyPartsAsync(key, cancellationToken);
	}

	private async Task<(WorkItem? WorkItem, ActivityType? Activity)> EnsureKeyPartsAsync(TimeRowKey key, CancellationToken cancellationToken)
	{
		WorkItem? workItem = null;
		if (key.WorkItemId is { } wi)
		{
			workItem = await db.Set<WorkItem>().AsNoTracking().FirstOrDefaultAsync(w => w.Id == wi, cancellationToken)
				?? throw new NotFoundException("Work item not found.");
			if (workItem.ProjectId != key.ProjectId)
				throw new RuleViolation(ErrorCodes.Timesheets.WorkItemMismatch, 400).ToException();
		}
		ActivityType? activity = null;
		if (key.ActivityTypeId is { } at)
		{
			activity = await db.Set<ActivityType>().AsNoTracking().FirstOrDefaultAsync(a => a.Id == at, cancellationToken)
				?? throw new NotFoundException("Activity type not found.");
		}
		return (workItem, activity);
	}

	/// <summary>Entries of one cell, oldest first (tracked).</summary>
	public Task<List<TimeEntry>> CellEntriesAsync(Guid personId, TimeRowKey key, DateOnly date, CancellationToken cancellationToken = default) =>
		db.Set<TimeEntry>()
			.Where(e => e.PersonId == personId && e.Date == date && e.ProjectId == key.ProjectId && e.WorkItemId == key.WorkItemId && e.ActivityTypeId == key.ActivityTypeId)
			.OrderBy(e => e.CreatedAt).ThenBy(e => e.Id)
			.ToListAsync(cancellationToken);

	/// <summary>
	/// Sets (or, with <paramref name="add"/>, adds to) the hours of a cell after checking every rule. 0 hours deletes the cell.
	/// <paramref name="comment"/>: in replace mode it is the new comment; in add mode null keeps the existing one.
	/// <paramref name="dryRun"/> only validates (CSV preview); <paramref name="pendingDayHours"/> adds hours of the same day not saved yet.
	/// </summary>
	public async Task<CellWriteResult> WriteCellAsync(
		Guid personId,
		TimeRowKey key,
		DateOnly date,
		decimal hours,
		string? comment,
		bool add,
		bool dryRun = false,
		decimal pendingDayHours = 0,
		CancellationToken cancellationToken = default)
	{
		if (hours < 0)
			throw new RuleViolation(ErrorCodes.Timesheets.InvalidHours, 400).ToException();
		var company = await CompanyAsync(cancellationToken);
		var rules = company.TimeEntryRules;
		var today = HoursRules.LocalToday(clock.GetUtcNow(), company.Timezone);
		var weekStart = HoursRules.WeekStartOf(date);

		var project = await db.Set<Project>().AsNoTracking().Where(p => p.Id == key.ProjectId)
			.Select(p => new
			{
				p.Status,
				p.IsBillable,
				Allowed = p.IsInternal || p.Assignments.Any(a => a.PersonId == personId && a.From <= date && (a.To == null || a.To >= date)),
			})
			.FirstOrDefaultAsync(cancellationToken) ?? throw new NotFoundException("Project not found.");
		var (workItem, activity) = await EnsureKeyPartsAsync(key, cancellationToken);

		var cell = await CellEntriesAsync(personId, key, date, cancellationToken);
		var current = cell.Sum(e => e.Hours);
		var newHours = add ? current + hours : hours;
		var newComment = add && comment is null ? cell.FirstOrDefault()?.Comment : comment;
		newComment = string.IsNullOrWhiteSpace(newComment) ? null : newComment.Trim();
		var dayHours = await db.Set<TimeEntry>().Where(e => e.PersonId == personId && e.Date == date).SumAsync(e => (decimal?)e.Hours, cancellationToken) ?? 0m;
		var otherHours = dayHours - current + pendingDayHours;
		var timesheet = await db.Set<Timesheet>().FirstOrDefaultAsync(t => t.PersonId == personId && t.WeekStart == weekStart, cancellationToken);
		var expected = rules.RequireCommentOnOvertime
			? (await calendar.GetAsync(personId, date, date, cancellationToken)).ExpectedHours
			: 0m;

		var violation = HoursRules.Evaluate(new EntryRuleInput(
			date, today, newHours, otherHours, newComment, rules, expected,
			activity?.RequiresComment == true, timesheet?.Status,
			await IsPeriodClosedAsync(date, cancellationToken),
			project.Allowed, project.Status == ProjectStatus.Closed));
		if (violation is not null)
			throw violation.ToException();
		if (newHours > 0 && activity is { IsActive: false } && cell.Count == 0)
			throw new RuleViolation(ErrorCodes.Timesheets.ActivityInactive, 400).ToException();

		if (dryRun)
			return new CellWriteResult(new WeekCellDto(date, newHours, newComment, cell.FirstOrDefault()?.Id), otherHours + newHours, timesheet?.Status ?? TimesheetStatus.Draft);

		timesheet ??= await GetOrCreateTimesheetAsync(personId, weekStart, cancellationToken);
		if (timesheet.Status == TimesheetStatus.Approved)
		{
			// Only reachable when the company does not lock approved weeks: a change sends the week back to draft.
			timesheet.Status = TimesheetStatus.Draft;
			timesheet.DecidedAt = null;
			timesheet.DecidedById = null;
		}

		var external = workItem is not null && workItem.Source != WorkItemSource.Internal;
		TimeEntry? kept = null;
		var removed = new List<TimeEntry>();
		if (newHours == 0)
		{
			removed.AddRange(cell);
		}
		else
		{
			kept = cell.FirstOrDefault();
			if (kept is null)
			{
				kept = new TimeEntry
				{
					PersonId = personId,
					Timesheet = timesheet,
					Date = date,
					ProjectId = key.ProjectId,
					WorkItemId = key.WorkItemId,
					ActivityTypeId = key.ActivityTypeId,
				};
				db.Set<TimeEntry>().Add(kept);
			}
			kept.TimesheetId = timesheet.Id;
			kept.Hours = newHours;
			kept.Comment = newComment;
			kept.IsBillable = project.IsBillable && (activity?.IsBillableDefault ?? true);
			removed.AddRange(cell.Skip(1));
		}

		if (external)
		{
			foreach (var entry in removed.Where(e => e.ExternalSyncedAt is not null || e.ExternalWorklogId is not null))
				await ExternalHoursDispatcher.RetireAsync(services.GetServices<IExternalHoursPublisher>(), entry.Id, RetireTimeout, logger);
		}
		db.Set<TimeEntry>().RemoveRange(removed);
		await db.SaveChangesAsync(cancellationToken);
		if (external && kept is not null)
			publishQueue.Enqueue(kept.Id);

		return new CellWriteResult(new WeekCellDto(date, newHours, kept?.Comment, kept?.Id), otherHours - pendingDayHours + newHours, timesheet.Status);
	}

	/// <summary>Deletes entries (row removal) after checking locks; retires the published ones from the boards.</summary>
	public async Task<int> DeleteEntriesAsync(IReadOnlyList<TimeEntry> entries, CancellationToken cancellationToken = default)
	{
		foreach (var month in entries.Select(e => new DateOnly(e.Date.Year, e.Date.Month, 1)).Distinct())
		{
			if (await IsPeriodClosedAsync(month, cancellationToken))
				throw new RuleViolation(ErrorCodes.Timesheets.PeriodClosed, 409).ToException();
		}
		var published = entries.Where(e => e.ExternalSyncedAt is not null || e.ExternalWorklogId is not null).ToList();
		foreach (var entry in published)
			await ExternalHoursDispatcher.RetireAsync(services.GetServices<IExternalHoursPublisher>(), entry.Id, RetireTimeout, logger);
		db.Set<TimeEntry>().RemoveRange(entries);
		return entries.Count;
	}
}
