using Quorum.Contracts.Common;
using Quorum.Contracts.Errors;
using Quorum.Contracts.TimeTracking;
using Quorum.Contracts.Security;
using Quorum.Model.TimeTracking;
using Quorum.Model.Security;
using Quorum.Services.Notifications;
using Quorum.Services.Security;

namespace Quorum.Services.TimeTracking;

/// <summary>Weeks of the people the user sees (TimeTracking.ViewTeam / TimeTracking.Approve) and their approval.</summary>
public interface IApprovalService
{
	Task<PagedResult<TimesheetSummaryDto>> ListAsync(TimesheetQuery query, CancellationToken cancellationToken = default);
	Task<PendingApprovalsDto> PendingAsync(int take, CancellationToken cancellationToken = default);
	Task<WeekGridDto> GetAsync(Guid id, CancellationToken cancellationToken = default);
	Task ApproveAsync(Guid id, CancellationToken cancellationToken = default);
	Task RejectAsync(Guid id, string reason, CancellationToken cancellationToken = default);
	Task<BatchDecisionResult> ApproveBatchAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default);
	Task<BatchDecisionResult> RejectBatchAsync(IReadOnlyCollection<Guid> ids, string reason, CancellationToken cancellationToken = default);
}

public sealed class ApprovalService(
	QuorumDbContext db,
	ICurrentUser currentUser,
	IVisibilityService visibility,
	ITimesheetService timesheets,
	IWorkCalendar calendar,
	INotifier notifier,
	IAuditLogger audit,
	TimeProvider clock) : IApprovalService
{
	public const string KindApproved = "hours.weekApproved";
	public const string KindRejected = "hours.weekRejected";

	/// <summary>Weeks of the user's people, or of everyone with TimeTracking.ViewAll (never their own, unless administrator).</summary>
	private async Task<IQueryable<Timesheet>> VisibleAsync(CancellationToken cancellationToken)
	{
		if (!currentUser.HasPermission(QuorumPermissions.TimeTracking.ViewTeam) && !currentUser.HasPermission(QuorumPermissions.TimeTracking.Approve) && !currentUser.IsAdministrator)
			throw new ForbiddenException();
		var scope = await visibility.GetScopeAsync(cancellationToken);
		var query = db.Set<Timesheet>().AsNoTracking();
		if (scope.All)
			return query;
		if (scope.Has(ScopeAreas.Hours))
			return query.Where(t => t.PersonId != scope.Self);
		var team = scope.Team.ToList();
		return query.Where(t => team.Contains(t.PersonId));
	}

	public async Task<PagedResult<TimesheetSummaryDto>> ListAsync(TimesheetQuery query, CancellationToken cancellationToken = default)
	{
		var source = await VisibleAsync(cancellationToken);
		if (Enum.TryParse<TimesheetStatus>(query.Status, true, out var status))
			source = source.Where(t => t.Status == status);
		else
			source = source.Where(t => t.Status != TimesheetStatus.Draft);
		if (query.PersonId is { } personId)
			source = source.Where(t => t.PersonId == personId);
		if (query.From is { } from)
			source = source.Where(t => t.WeekStart >= HoursRules.WeekStartOf(from));
		if (query.To is { } to)
			source = source.Where(t => t.WeekStart <= to);
		if (PagingExtensions.LikePattern(query.Search) is { } like)
			source = source.Where(t => EF.Functions.ILike(t.Person.FirstName + " " + t.Person.LastName, like));
		var ordered = query.Sort switch
		{
			"Person" => query.Desc ? source.OrderByDescending(t => t.Person.LastName) : source.OrderBy(t => t.Person.LastName),
			"WeekStart" => query.Desc ? source.OrderByDescending(t => t.WeekStart) : source.OrderBy(t => t.WeekStart),
			_ => source.OrderBy(t => t.Status == TimesheetStatus.Submitted ? 0 : 1).ThenByDescending(t => t.WeekStart).ThenBy(t => t.Person.LastName),
		};
		var page = await Project(ordered).ToPagedResultAsync(query, cancellationToken);
		return page with { Items = await WithCalendarAsync(page.Items, cancellationToken) };
	}

	/// <summary>Expected and absence hours of each week (from the person's calendar: holidays and approved absences).</summary>
	private async Task<IReadOnlyList<TimesheetSummaryDto>> WithCalendarAsync(IReadOnlyList<TimesheetSummaryDto> items, CancellationToken cancellationToken)
	{
		var result = new List<TimesheetSummaryDto>(items.Count);
		var calendars = new Dictionary<DateOnly, IReadOnlyDictionary<Guid, PersonCalendar>>();
		foreach (var week in items.Select(i => i.WeekStart).Distinct())
			calendars[week] = await calendar.GetAsync(items.Where(i => i.WeekStart == week).Select(i => i.PersonId).ToList(), week, week.AddDays(6), cancellationToken);
		foreach (var item in items)
		{
			result.Add(calendars[item.WeekStart].TryGetValue(item.PersonId, out var personCalendar)
				? item with { ExpectedHours = personCalendar.ExpectedHours, AbsenceHours = personCalendar.AbsenceHours }
				: item);
		}
		return result;
	}

	private static IQueryable<TimesheetSummaryDto> Project(IQueryable<Timesheet> source) =>
		source.Select(t => new TimesheetSummaryDto(
			t.Id, t.PersonId, t.Person.FirstName + " " + t.Person.LastName, t.WeekStart, t.Status.ToString(),
			t.Entries.Sum(e => (decimal?)e.Hours) ?? 0m, t.SubmittedAt, t.RejectionReason, t.DecidedAt,
			t.DecidedBy != null ? t.DecidedBy.DisplayName : null));

	public async Task<PendingApprovalsDto> PendingAsync(int take, CancellationToken cancellationToken = default)
	{
		if (!currentUser.HasPermission(QuorumPermissions.TimeTracking.Approve) && !currentUser.IsAdministrator)
			return new PendingApprovalsDto(0, []);
		var source = (await VisibleAsync(cancellationToken)).Where(t => t.Status == TimesheetStatus.Submitted);
		if (currentUser.PersonId is { } me)
			source = source.Where(t => t.PersonId != me);
		var count = await source.CountAsync(cancellationToken);
		var latest = await Project(source.OrderBy(t => t.SubmittedAt)).Take(Math.Clamp(take, 1, 20)).ToListAsync(cancellationToken);
		return new PendingApprovalsDto(count, await WithCalendarAsync(latest, cancellationToken));
	}

	public async Task<WeekGridDto> GetAsync(Guid id, CancellationToken cancellationToken = default)
	{
		var timesheet = await (await VisibleAsync(cancellationToken)).Where(t => t.Id == id).Select(t => new { t.PersonId, t.WeekStart }).FirstOrDefaultAsync(cancellationToken)
			?? throw new NotFoundException();
		return await timesheets.BuildWeekAsync(timesheet.PersonId, timesheet.WeekStart, ownerView: false, cancellationToken);
	}

	public async Task ApproveAsync(Guid id, CancellationToken cancellationToken = default) => await DecideAsync(id, approve: true, null, cancellationToken);

	public async Task RejectAsync(Guid id, string reason, CancellationToken cancellationToken = default)
	{
		if (string.IsNullOrWhiteSpace(reason))
			throw new ValidationRuleException(ErrorCodes.Timesheets.ReasonRequired);
		await DecideAsync(id, approve: false, reason.Trim(), cancellationToken);
	}

	public Task<BatchDecisionResult> ApproveBatchAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default) =>
		BatchAsync(ids, id => ApproveAsync(id, cancellationToken));

	public Task<BatchDecisionResult> RejectBatchAsync(IReadOnlyCollection<Guid> ids, string reason, CancellationToken cancellationToken = default)
	{
		if (string.IsNullOrWhiteSpace(reason))
			throw new ValidationRuleException(ErrorCodes.Timesheets.ReasonRequired);
		return BatchAsync(ids, id => RejectAsync(id, reason, cancellationToken));
	}

	private static async Task<BatchDecisionResult> BatchAsync(IReadOnlyCollection<Guid> ids, Func<Guid, Task> action)
	{
		var errors = new List<BatchItemError>();
		var processed = 0;
		foreach (var id in ids.Distinct())
		{
			try
			{
				await action(id);
				processed++;
			}
			catch (QuorumException ex)
			{
				errors.Add(new BatchItemError(id, ex.Code));
			}
		}
		return new BatchDecisionResult(processed, errors);
	}

	private async Task DecideAsync(Guid id, bool approve, string? reason, CancellationToken cancellationToken)
	{
		var timesheet = await db.Set<Timesheet>().Include(t => t.Person).FirstOrDefaultAsync(t => t.Id == id, cancellationToken) ?? throw new NotFoundException();
		// The week of someone who is not one of the user's people does not exist for them.
		var scope = await visibility.GetScopeAsync(cancellationToken);
		if (!scope.IncludesInTeam(timesheet.PersonId) && !scope.Has(ScopeAreas.Hours) && timesheet.PersonId != scope.Self)
			throw new NotFoundException();
		await visibility.EnsureCanActOnAsync(timesheet.PersonId, QuorumPermissions.TimeTracking.Approve, cancellationToken);
		if (timesheet.PersonId == currentUser.PersonId && !currentUser.IsAdministrator)
			throw new ForbiddenException();
		if (timesheet.Status != TimesheetStatus.Submitted)
			throw new QuorumException(ErrorCodes.Timesheets.InvalidStatus, 409);
		timesheet.Status = approve ? TimesheetStatus.Approved : TimesheetStatus.Rejected;
		timesheet.DecidedAt = clock.GetUtcNow();
		timesheet.DecidedById = currentUser.UserId;
		timesheet.RejectionReason = reason;
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(approve ? "timesheets.approve" : "timesheets.reject", nameof(Timesheet), id.ToString(), new { timesheet.PersonId, timesheet.WeekStart, reason }, cancellationToken);

		var users = await db.Set<User>().AsNoTracking().Where(u => u.PersonId == timesheet.PersonId && u.IsActive).Select(u => u.Id).ToListAsync(cancellationToken);
		var week = timesheet.WeekStart.ToString("dd/MM", System.Globalization.CultureInfo.InvariantCulture);
		var message = approve
			? new NotificationMessage(KindApproved, $"Tu semana del {week} fue aprobada", null, $"/hours?week={timesheet.WeekStart:yyyy-MM-dd}")
			: new NotificationMessage(KindRejected, $"Tu semana del {week} fue rechazada", reason, $"/hours?week={timesheet.WeekStart:yyyy-MM-dd}");
		await notifier.NotifyAsync(users, message, cancellationToken);
	}
}
