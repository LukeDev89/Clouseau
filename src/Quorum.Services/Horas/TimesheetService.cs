using Quorum.Contracts.Errores;
using Quorum.Contracts.Horas;
using Quorum.Contracts.Notificaciones;
using Quorum.Contracts.Seguridad;
using Quorum.Model.Horas;
using Quorum.Model.Personas;
using Quorum.Model.Proyectos;
using Quorum.Model.Seguridad;
using Quorum.Model.Tableros;
using Quorum.Services.Notificaciones;
using Quorum.Services.Seguridad;

namespace Quorum.Services.Horas;

/// <summary>"My hours": the weekly grid, its rows, the monthly calendar, "My tasks" and the home summary of the current user.</summary>
public interface ITimesheetService
{
	Task<WeekGridDto> GetWeekAsync(DateOnly weekStart, Guid? personId, CancellationToken cancellationToken = default);
	Task<SaveCellResponse> SaveCellAsync(SaveCellRequest request, CancellationToken cancellationToken = default);
	Task AddRowAsync(WeekRowRequest request, CancellationToken cancellationToken = default);
	Task<WeekActionResult> RemoveRowAsync(WeekRowRequest request, CancellationToken cancellationToken = default);
	Task PinRowAsync(PinRowRequest request, CancellationToken cancellationToken = default);
	Task<WeekActionResult> CopyPreviousWeekAsync(WeekRequest request, CancellationToken cancellationToken = default);
	Task<SaveCellResponse> FillDayAsync(FillDayRequest request, CancellationToken cancellationToken = default);
	Task<WeekGridDto> SubmitAsync(WeekRequest request, CancellationToken cancellationToken = default);
	Task<MonthCalendarDto> GetMonthAsync(int year, int month, CancellationToken cancellationToken = default);
	Task<MyTasksDto> GetMyTasksAsync(string? search, CancellationToken cancellationToken = default);
	Task<EntryOptionsDto> GetOptionsAsync(CancellationToken cancellationToken = default);
	Task<MyWeekSummaryDto> GetMyWeekSummaryAsync(CancellationToken cancellationToken = default);

	/// <summary>Grid of any week (approvals detail, read only for the viewer).</summary>
	Task<WeekGridDto> BuildWeekAsync(Guid personId, DateOnly weekStart, bool ownerView, CancellationToken cancellationToken = default);
}

public sealed class TimesheetService(
	QuorumDbContext db,
	ICurrentUser currentUser,
	IVisibilityService visibility,
	ICalendarioLaboral calendar,
	TimeEntryEngine engine,
	INotifier notifier,
	IAuditLogger audit,
	TimeProvider clock) : ITimesheetService
{
	public const string KindSubmitted = "horas.semanaEnviada";

	private readonly record struct RowKey(Guid ProjectId, Guid? WorkItemId, Guid? ActivityTypeId)
	{
		public static RowKey From(TimeRowKey k) => new(k.ProjectId, k.WorkItemId, k.ActivityTypeId);
	}

	private Guid Me => currentUser.PersonId ?? throw new QuorumException(ErrorCodes.Timesheets.NoPerson, "The user has no person.", 409);

	public async Task<WeekGridDto> GetWeekAsync(DateOnly weekStart, Guid? personId, CancellationToken cancellationToken = default)
	{
		weekStart = HoursRules.WeekStartOf(weekStart);
		if (personId is { } other && other != currentUser.PersonId)
		{
			if (!await visibility.CanActOnAsync(other, QuorumPermissions.Horas.VerEquipo, cancellationToken)
				&& !await visibility.CanActOnAsync(other, QuorumPermissions.Horas.Aprobar, cancellationToken))
				throw new ForbiddenException();
			return await BuildWeekAsync(other, weekStart, ownerView: false, cancellationToken);
		}
		return await BuildWeekAsync(Me, weekStart, ownerView: true, cancellationToken);
	}

	public async Task<WeekGridDto> BuildWeekAsync(Guid personId, DateOnly weekStart, bool ownerView, CancellationToken cancellationToken = default)
	{
		var weekEnd = weekStart.AddDays(6);
		var company = await engine.CompanyAsync(cancellationToken);
		var today = await engine.TodayAsync(cancellationToken);
		var person = await db.Set<Person>().AsNoTracking().Where(p => p.Id == personId)
			.Select(p => new { p.FirstName, p.LastName }).FirstOrDefaultAsync(cancellationToken) ?? throw new NotFoundException("Person not found.");
		var timesheet = await db.Set<Timesheet>().AsNoTracking().Where(t => t.PersonId == personId && t.WeekStart == weekStart)
			.Select(t => new { t.Id, t.Status, t.RejectionReason, t.SubmittedAt, t.DecidedAt, DecidedBy = t.DecidedBy != null ? t.DecidedBy.DisplayName : null })
			.FirstOrDefaultAsync(cancellationToken);
		var entries = await db.Set<TimeEntry>().AsNoTracking()
			.Where(e => e.PersonId == personId && e.Date >= weekStart && e.Date <= weekEnd)
			.OrderBy(e => e.CreatedAt)
			.Select(e => new { e.Id, e.Date, e.ProjectId, e.WorkItemId, e.ActivityTypeId, e.Hours, e.Comment })
			.ToListAsync(cancellationToken);
		var explicitRows = timesheet is null
			? []
			: await db.Set<TimesheetRow>().AsNoTracking().Where(r => r.TimesheetId == timesheet.Id).OrderBy(r => r.Order)
				.Select(r => new RowKey(r.ProjectId, r.WorkItemId, r.ActivityTypeId)).ToListAsync(cancellationToken);
		var pinned = (await db.Set<PinnedTimeRow>().AsNoTracking().Where(r => r.PersonId == personId)
			.Select(r => new RowKey(r.ProjectId, r.WorkItemId, r.ActivityTypeId)).ToListAsync(cancellationToken)).ToHashSet();

		var keys = pinned.Concat(explicitRows).Concat(entries.Select(e => new RowKey(e.ProjectId, e.WorkItemId, e.ActivityTypeId))).Distinct().ToList();
		var rows = await DescribeRowsAsync(keys, cancellationToken);
		var personCalendar = await calendar.ObtenerAsync(personId, weekStart, weekEnd, cancellationToken);
		var closedMonths = await db.Set<PeriodClose>().AsNoTracking()
			.Where(p => p.ReopenedAt == null && ((p.Year == weekStart.Year && p.Month == weekStart.Month) || (p.Year == weekEnd.Year && p.Month == weekEnd.Month)))
			.Select(p => new { p.Year, p.Month }).ToListAsync(cancellationToken);

		var byDay = entries.GroupBy(e => e.Date).ToDictionary(g => g.Key, g => g.Sum(e => e.Hours));
		var days = personCalendar.Dias.Select(d => new WeekDayDto(
			d.Fecha,
			HoursRules.DayKind(d.Tipo),
			d.HorasEsperadas,
			d.Detalle,
			d.Fecha > today,
			closedMonths.Any(m => m.Year == d.Fecha.Year && m.Month == d.Fecha.Month),
			byDay.GetValueOrDefault(d.Fecha),
			d.EsHabil && d.Fecha <= today && byDay.GetValueOrDefault(d.Fecha) < d.HorasEsperadas)).ToList();

		var gridRows = rows
			.Select(r =>
			{
				var key = new RowKey(r.ProjectId, r.WorkItemId, r.ActivityTypeId);
				var cells = Enumerable.Range(0, 7).Select(i =>
				{
					var date = weekStart.AddDays(i);
					var cellEntries = entries.Where(e => e.Date == date && new RowKey(e.ProjectId, e.WorkItemId, e.ActivityTypeId) == key).ToList();
					return new WeekCellDto(date, cellEntries.Sum(e => e.Hours), cellEntries.Select(e => e.Comment).FirstOrDefault(c => !string.IsNullOrEmpty(c)), cellEntries.FirstOrDefault()?.Id);
				}).ToList();
				return r with { IsPinned = pinned.Contains(key), Cells = cells };
			})
			.OrderByDescending(r => r.IsPinned)
			.ThenBy(r => r.ProjectCode, StringComparer.OrdinalIgnoreCase)
			.ThenBy(r => r.WorkItemTitle ?? string.Empty, StringComparer.OrdinalIgnoreCase)
			.ThenBy(r => r.ActivityName ?? string.Empty, StringComparer.OrdinalIgnoreCase)
			.ToList();

		var status = timesheet?.Status ?? TimesheetStatus.Draft;
		var editable = HoursRules.IsWeekEditable(timesheet?.Status, company.TimeEntryRules);
		return new WeekGridDto(
			personId,
			$"{person.FirstName} {person.LastName}".Trim(),
			weekStart,
			timesheet?.Id,
			status.ToString(),
			timesheet?.RejectionReason,
			timesheet?.SubmittedAt,
			timesheet?.DecidedAt,
			timesheet?.DecidedBy,
			ownerView && editable,
			editable ? null : status.ToString(),
			personCalendar.JornadaHoras,
			personCalendar.HorasEsperadas,
			entries.Sum(e => e.Hours),
			company.TimeEntryRules.MaxHoursPerDay,
			company.TimeEntryRules.AllowFutureDays,
			today,
			days,
			gridRows);
	}

	/// <summary>Names and colors of each row (cells empty).</summary>
	private async Task<List<WeekRowDto>> DescribeRowsAsync(IReadOnlyCollection<RowKey> keys, CancellationToken cancellationToken)
	{
		if (keys.Count == 0)
			return [];
		var projectIds = keys.Select(k => k.ProjectId).Distinct().ToList();
		var workItemIds = keys.Where(k => k.WorkItemId is not null).Select(k => k.WorkItemId!.Value).Distinct().ToList();
		var activityIds = keys.Where(k => k.ActivityTypeId is not null).Select(k => k.ActivityTypeId!.Value).Distinct().ToList();
		var projects = await db.Set<Project>().AsNoTracking().Where(p => projectIds.Contains(p.Id))
			.Select(p => new { p.Id, p.Code, p.Name, p.Color, p.IsInternal }).ToDictionaryAsync(p => p.Id, cancellationToken);
		var workItems = await db.Set<WorkItem>().AsNoTracking().Where(w => workItemIds.Contains(w.Id))
			.Select(w => new { w.Id, w.ExternalKey, w.Title, w.Url, w.Source }).ToDictionaryAsync(w => w.Id, cancellationToken);
		var activities = await db.Set<ActivityType>().AsNoTracking().Where(a => activityIds.Contains(a.Id))
			.Select(a => new { a.Id, a.Name, a.Color, a.RequiresComment }).ToDictionaryAsync(a => a.Id, cancellationToken);
		return keys.Where(k => projects.ContainsKey(k.ProjectId)).Select(k =>
		{
			var p = projects[k.ProjectId];
			var w = k.WorkItemId is { } wi ? workItems.GetValueOrDefault(wi) : null;
			var a = k.ActivityTypeId is { } ai ? activities.GetValueOrDefault(ai) : null;
			return new WeekRowDto(p.Id, p.Code, p.Name, p.Color, p.IsInternal, k.WorkItemId, w?.ExternalKey, w?.Title, w?.Url, w?.Source.ToString(),
				k.ActivityTypeId, a?.Name, a?.Color, a?.RequiresComment == true, false, []);
		}).ToList();
	}

	public async Task<SaveCellResponse> SaveCellAsync(SaveCellRequest request, CancellationToken cancellationToken = default)
	{
		var result = await engine.WriteCellAsync(Me, request, request.Date, request.Hours, request.Comment, add: false, cancellationToken: cancellationToken);
		return new SaveCellResponse(result.Cell, result.DayTotal, result.Status.ToString());
	}

	public async Task AddRowAsync(WeekRowRequest request, CancellationToken cancellationToken = default)
	{
		var me = Me;
		var weekStart = HoursRules.WeekStartOf(request.WeekStart);
		await engine.EnsureWeekEditableAsync(me, weekStart, cancellationToken);
		var today = await engine.TodayAsync(cancellationToken);
		// The assignment has to be in force on some day of the week (today if it is this week).
		var reference = today >= weekStart && today <= weekStart.AddDays(6) ? today : weekStart;
		if (!await RowUsableInWeekAsync(me, request, weekStart, cancellationToken))
			await engine.EnsureRowUsableAsync(me, request, reference, cancellationToken);
		await AddRowsAsync(me, weekStart, [RowKey.From(request)], cancellationToken);
	}

	private async Task<bool> RowUsableInWeekAsync(Guid personId, TimeRowKey key, DateOnly weekStart, CancellationToken cancellationToken)
	{
		var weekEnd = weekStart.AddDays(6);
		return await db.Set<Project>().AnyAsync(p => p.Id == key.ProjectId && p.Status != ProjectStatus.Closed
			&& (p.IsInternal || p.Assignments.Any(a => a.PersonId == personId && a.From <= weekEnd && (a.To == null || a.To >= weekStart))), cancellationToken)
			&& (key.WorkItemId is null || await db.Set<WorkItem>().AnyAsync(w => w.Id == key.WorkItemId && w.ProjectId == key.ProjectId, cancellationToken))
			&& (key.ActivityTypeId is null || await db.Set<ActivityType>().AnyAsync(a => a.Id == key.ActivityTypeId, cancellationToken));
	}

	/// <summary>Adds the rows that are not in the week yet (explicit or with hours). Returns how many were added.</summary>
	private async Task<int> AddRowsAsync(Guid personId, DateOnly weekStart, IReadOnlyList<RowKey> keys, CancellationToken cancellationToken)
	{
		var timesheet = await engine.GetOrCreateTimesheetAsync(personId, weekStart, cancellationToken);
		var weekEnd = weekStart.AddDays(6);
		var existing = (await db.Set<TimesheetRow>().Where(r => r.TimesheetId == timesheet.Id)
				.Select(r => new RowKey(r.ProjectId, r.WorkItemId, r.ActivityTypeId)).ToListAsync(cancellationToken))
			.Concat(await db.Set<TimeEntry>().Where(e => e.PersonId == personId && e.Date >= weekStart && e.Date <= weekEnd)
				.Select(e => new RowKey(e.ProjectId, e.WorkItemId, e.ActivityTypeId)).ToListAsync(cancellationToken))
			.ToHashSet();
		var order = await db.Set<TimesheetRow>().Where(r => r.TimesheetId == timesheet.Id).MaxAsync(r => (int?)r.Order, cancellationToken) ?? 0;
		var added = 0;
		foreach (var key in keys.Distinct().Where(existing.Add))
		{
			db.Set<TimesheetRow>().Add(new TimesheetRow
			{
				TimesheetId = timesheet.Id,
				ProjectId = key.ProjectId,
				WorkItemId = key.WorkItemId,
				ActivityTypeId = key.ActivityTypeId,
				Order = ++order,
			});
			added++;
		}
		await db.SaveChangesAsync(cancellationToken);
		return added;
	}

	public async Task<WeekActionResult> RemoveRowAsync(WeekRowRequest request, CancellationToken cancellationToken = default)
	{
		var me = Me;
		var weekStart = HoursRules.WeekStartOf(request.WeekStart);
		var weekEnd = weekStart.AddDays(6);
		await engine.EnsureWeekEditableAsync(me, weekStart, cancellationToken);
		var entries = await db.Set<TimeEntry>()
			.Where(e => e.PersonId == me && e.Date >= weekStart && e.Date <= weekEnd
				&& e.ProjectId == request.ProjectId && e.WorkItemId == request.WorkItemId && e.ActivityTypeId == request.ActivityTypeId)
			.ToListAsync(cancellationToken);
		var removed = await engine.DeleteEntriesAsync(entries, cancellationToken);
		var rows = await db.Set<TimesheetRow>()
			.Where(r => r.Timesheet.PersonId == me && r.Timesheet.WeekStart == weekStart
				&& r.ProjectId == request.ProjectId && r.WorkItemId == request.WorkItemId && r.ActivityTypeId == request.ActivityTypeId)
			.ToListAsync(cancellationToken);
		db.Set<TimesheetRow>().RemoveRange(rows);
		await db.SaveChangesAsync(cancellationToken);
		return new WeekActionResult(removed);
	}

	public async Task PinRowAsync(PinRowRequest request, CancellationToken cancellationToken = default)
	{
		var me = Me;
		var existing = await db.Set<PinnedTimeRow>()
			.Where(r => r.PersonId == me && r.ProjectId == request.ProjectId && r.WorkItemId == request.WorkItemId && r.ActivityTypeId == request.ActivityTypeId)
			.ToListAsync(cancellationToken);
		if (request.Pinned && existing.Count == 0)
		{
			await engine.EnsureRowUsableAsync(me, request, await engine.TodayAsync(cancellationToken), cancellationToken);
			db.Set<PinnedTimeRow>().Add(new PinnedTimeRow { PersonId = me, ProjectId = request.ProjectId, WorkItemId = request.WorkItemId, ActivityTypeId = request.ActivityTypeId });
		}
		else if (!request.Pinned)
		{
			db.Set<PinnedTimeRow>().RemoveRange(existing);
		}
		await db.SaveChangesAsync(cancellationToken);
	}

	public async Task<WeekActionResult> CopyPreviousWeekAsync(WeekRequest request, CancellationToken cancellationToken = default)
	{
		var me = Me;
		var weekStart = HoursRules.WeekStartOf(request.WeekStart);
		await engine.EnsureWeekEditableAsync(me, weekStart, cancellationToken);
		var previous = weekStart.AddDays(-7);
		var previousEnd = previous.AddDays(6);
		var keys = (await db.Set<TimesheetRow>().AsNoTracking().Where(r => r.Timesheet.PersonId == me && r.Timesheet.WeekStart == previous)
				.OrderBy(r => r.Order).Select(r => new RowKey(r.ProjectId, r.WorkItemId, r.ActivityTypeId)).ToListAsync(cancellationToken))
			.Concat(await db.Set<TimeEntry>().AsNoTracking().Where(e => e.PersonId == me && e.Date >= previous && e.Date <= previousEnd)
				.OrderBy(e => e.Date).Select(e => new RowKey(e.ProjectId, e.WorkItemId, e.ActivityTypeId)).ToListAsync(cancellationToken))
			.Distinct()
			.ToList();
		// Only rows still usable this week (assignment in force, project open, task still active).
		var usable = new List<RowKey>();
		foreach (var key in keys)
		{
			var probe = new TimeRowKey { ProjectId = key.ProjectId, WorkItemId = key.WorkItemId, ActivityTypeId = key.ActivityTypeId };
			if (await RowUsableInWeekAsync(me, probe, weekStart, cancellationToken)
				&& (key.WorkItemId is null || await db.Set<WorkItem>().AnyAsync(w => w.Id == key.WorkItemId && w.IsActive, cancellationToken)))
				usable.Add(key);
		}
		return new WeekActionResult(usable.Count == 0 ? 0 : await AddRowsAsync(me, weekStart, usable, cancellationToken));
	}

	public async Task<SaveCellResponse> FillDayAsync(FillDayRequest request, CancellationToken cancellationToken = default)
	{
		var me = Me;
		var day = (await calendar.ObtenerAsync(me, request.Date, request.Date, cancellationToken)).Dias.Single();
		var logged = await db.Set<TimeEntry>().Where(e => e.PersonId == me && e.Date == request.Date).SumAsync(e => (decimal?)e.Hours, cancellationToken) ?? 0m;
		// Down to a quarter so the cell always holds a valid amount.
		var missing = Math.Floor((day.HorasEsperadas - logged) / HoursFormat.Step) * HoursFormat.Step;
		if (missing <= 0)
			throw new QuorumException(ErrorCodes.Timesheets.NothingToFill, "The day is already complete.", 409);
		var result = await engine.WriteCellAsync(me, request, request.Date, missing, request.Comment, add: true, cancellationToken: cancellationToken);
		return new SaveCellResponse(result.Cell, result.DayTotal, result.Status.ToString());
	}

	public async Task<WeekGridDto> SubmitAsync(WeekRequest request, CancellationToken cancellationToken = default)
	{
		var me = Me;
		var weekStart = HoursRules.WeekStartOf(request.WeekStart);
		var timesheet = await engine.GetOrCreateTimesheetAsync(me, weekStart, cancellationToken);
		if (timesheet.Status is not (TimesheetStatus.Draft or TimesheetStatus.Rejected))
			throw new QuorumException(ErrorCodes.Timesheets.InvalidStatus, "Only draft or rejected weeks can be submitted.", 409);
		timesheet.Status = TimesheetStatus.Submitted;
		timesheet.SubmittedAt = clock.GetUtcNow();
		timesheet.DecidedAt = null;
		timesheet.DecidedById = null;
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync("timesheets.submit", nameof(Timesheet), timesheet.Id.ToString(), new { weekStart }, cancellationToken);

		// Lets the manager know there is a week to approve.
		var person = await db.Set<Person>().AsNoTracking().Where(p => p.Id == me).Select(p => new { p.FirstName, p.LastName, p.ManagerId }).FirstAsync(cancellationToken);
		if (person.ManagerId is { } managerId)
		{
			var managerUsers = await db.Set<User>().AsNoTracking().Where(u => u.PersonId == managerId && u.IsActive).Select(u => u.Id).ToListAsync(cancellationToken);
			await notifier.NotifyAsync(managerUsers, new NotificationMessage(KindSubmitted,
				$"{person.FirstName} {person.LastName} envió su semana del {weekStart:dd/MM}", "Está pendiente de tu aprobación.", "/equipo"), cancellationToken);
		}
		return await BuildWeekAsync(me, weekStart, ownerView: true, cancellationToken);
	}

	public async Task<MonthCalendarDto> GetMonthAsync(int year, int month, CancellationToken cancellationToken = default)
	{
		if (month is < 1 or > 12 || year is < 2000 or > 2100)
			throw new ValidationRuleException("Invalid month.");
		var me = Me;
		var first = new DateOnly(year, month, 1);
		var last = first.AddMonths(1).AddDays(-1);
		var today = await engine.TodayAsync(cancellationToken);
		var personCalendar = await calendar.ObtenerAsync(me, first, last, cancellationToken);
		var hours = await db.Set<TimeEntry>().AsNoTracking().Where(e => e.PersonId == me && e.Date >= first && e.Date <= last)
			.GroupBy(e => e.Date).Select(g => new { Date = g.Key, Hours = g.Sum(e => e.Hours) }).ToDictionaryAsync(x => x.Date, x => x.Hours, cancellationToken);
		var firstWeek = HoursRules.WeekStartOf(first);
		var weeks = await db.Set<Timesheet>().AsNoTracking().Where(t => t.PersonId == me && t.WeekStart >= firstWeek && t.WeekStart <= last)
			.ToDictionaryAsync(t => t.WeekStart, t => t.Status.ToString(), cancellationToken);
		var closed = await engine.IsPeriodClosedAsync(first, cancellationToken);
		var days = personCalendar.Dias.Select(d => new MonthDayDto(d.Fecha, HoursRules.DayKind(d.Tipo), d.HorasEsperadas, hours.GetValueOrDefault(d.Fecha), d.Detalle,
			weeks.GetValueOrDefault(HoursRules.WeekStartOf(d.Fecha)), d.Fecha > today)).ToList();
		return new MonthCalendarDto(year, month, personCalendar.HorasEsperadas, hours.Values.Sum(), closed, days);
	}

	public async Task<MyTasksDto> GetMyTasksAsync(string? search, CancellationToken cancellationToken = default)
	{
		var me = Me;
		var today = await engine.TodayAsync(cancellationToken);
		var allowed = engine.AllowedProjects(me, today).Select(p => p.Id);
		var tasks = db.Set<WorkItem>().AsNoTracking()
			.Where(w => w.AssigneePersonId == me && w.IsActive && w.StateCategory != StateCategory.Done && allowed.Contains(w.ProjectId));
		if (PagingExtensions.LikePattern(search) is { } like)
			tasks = tasks.Where(w => EF.Functions.ILike(w.Title, like) || EF.Functions.ILike(w.ExternalKey ?? string.Empty, like)
				|| EF.Functions.ILike(w.Project.Code, like) || EF.Functions.ILike(w.Project.Name, like));
		var list = await tasks
			.Select(w => new
			{
				w.Id, w.ProjectId, w.Project.Code, w.Project.Name, w.ExternalKey, w.Title, w.Type, w.State, w.SprintName, w.Source, w.Url, w.RemainingHours,
				w.StateCategory,
				InSprint = w.SprintStart != null && w.SprintStart <= today && (w.SprintEnd == null || w.SprintEnd >= today),
			})
			.OrderByDescending(w => w.InSprint).ThenByDescending(w => w.StateCategory == StateCategory.InProgress).ThenBy(w => w.Code).ThenBy(w => w.Title)
			.Take(60)
			.ToListAsync(cancellationToken);

		var since = today.AddDays(-35);
		var recentKeys = await db.Set<TimeEntry>().AsNoTracking().Where(e => e.PersonId == me && e.Date >= since)
			.GroupBy(e => new { e.ProjectId, e.WorkItemId, e.ActivityTypeId })
			.Select(g => new { g.Key.ProjectId, g.Key.WorkItemId, g.Key.ActivityTypeId, Last = g.Max(e => e.Date) })
			.OrderByDescending(g => g.Last).Take(20).ToListAsync(cancellationToken);
		var pinnedKeys = await db.Set<PinnedTimeRow>().AsNoTracking().Where(r => r.PersonId == me)
			.Select(r => new RowKey(r.ProjectId, r.WorkItemId, r.ActivityTypeId)).ToListAsync(cancellationToken);
		var lastByKey = recentKeys.ToDictionary(k => new RowKey(k.ProjectId, k.WorkItemId, k.ActivityTypeId), k => k.Last);
		var described = await DescribeRowsAsync(lastByKey.Keys.Concat(pinnedKeys).Distinct().ToList(), cancellationToken);
		var recent = described
			.Select(r =>
			{
				var key = new RowKey(r.ProjectId, r.WorkItemId, r.ActivityTypeId);
				return new RecentRowDto(r.ProjectId, r.ProjectCode, r.ProjectName, r.WorkItemId, r.WorkItemKey, r.WorkItemTitle, r.ActivityTypeId, r.ActivityName,
					pinnedKeys.Contains(key), lastByKey.GetValueOrDefault(key));
			})
			.Where(r => search is null || (r.ProjectCode + " " + r.ProjectName + " " + r.WorkItemTitle + " " + r.WorkItemKey + " " + r.ActivityName).Contains(search.Trim(), StringComparison.OrdinalIgnoreCase))
			.OrderByDescending(r => r.IsPinned).ThenByDescending(r => r.LastDate)
			.ToList();

		return new MyTasksDto(
			list.Select(w => new MyTaskDto(w.Id, w.ProjectId, w.Code, w.Name, w.ExternalKey, w.Title, w.Type, w.State, w.SprintName, w.InSprint, w.Source.ToString(), w.Url, w.RemainingHours)).ToList(),
			recent);
	}

	public async Task<EntryOptionsDto> GetOptionsAsync(CancellationToken cancellationToken = default)
	{
		var me = Me;
		var today = await engine.TodayAsync(cancellationToken);
		var projects = await engine.AllowedProjects(me, today).OrderByDescending(p => p.IsInternal).ThenBy(p => p.Code)
			.Select(p => new ProjectOptionDto(p.Id, p.Code, p.Name, p.IsInternal, p.Color)).ToListAsync(cancellationToken);
		var activities = await db.Set<ActivityType>().AsNoTracking().Where(a => a.IsActive).OrderBy(a => a.Name)
			.Select(a => new ActivityOptionDto(a.Id, a.Name, a.RequiresComment, a.Color)).ToListAsync(cancellationToken);
		return new EntryOptionsDto(projects, activities);
	}

	public async Task<MyWeekSummaryDto> GetMyWeekSummaryAsync(CancellationToken cancellationToken = default)
	{
		var me = Me;
		var today = await engine.TodayAsync(cancellationToken);
		var weekStart = HoursRules.WeekStartOf(today);
		var week = await BuildWeekAsync(me, weekStart, ownerView: true, cancellationToken);
		var incomplete = week.Days.Where(d => d.IsIncomplete).Select(d => d.Date).ToList();
		var missing = week.Days.Where(d => d.IsIncomplete).Sum(d => d.ExpectedHours - d.LoggedHours);

		// The previous week is pending if it was not sent and had something to load.
		var previous = weekStart.AddDays(-7);
		var previousStatus = await db.Set<Timesheet>().AsNoTracking().Where(t => t.PersonId == me && t.WeekStart == previous)
			.Select(t => (TimesheetStatus?)t.Status).FirstOrDefaultAsync(cancellationToken);
		DateOnly? pendingPrevious = null;
		if (previousStatus is null or TimesheetStatus.Draft or TimesheetStatus.Rejected
			&& (await calendar.ObtenerAsync(me, previous, previous.AddDays(6), cancellationToken)).HorasEsperadas > 0)
			pendingPrevious = previous;
		return new MyWeekSummaryDto(weekStart, week.Status, week.TotalHours, week.ExpectedHours, missing, incomplete, week.RejectionReason, pendingPrevious);
	}
}
