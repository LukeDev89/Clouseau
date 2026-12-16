using Quorum.Contracts.Errors;
using Quorum.Contracts.TimeTracking;
using Quorum.Model.TimeTracking;
using Quorum.Model.People;
using Quorum.Model.Security;
using Quorum.Services.Security;

namespace Quorum.Services.TimeTracking;

/// <summary>Monthly close of hours (TimeTracking.ClosePeriod): nothing can be logged in a closed month until it is reopened.</summary>
public interface IPeriodCloseService
{
	Task<IReadOnlyList<PeriodDto>> ListAsync(int year, CancellationToken cancellationToken = default);
	Task<PeriodSummaryDto> GetAsync(int year, int month, CancellationToken cancellationToken = default);
	Task<PeriodDto> CloseAsync(int year, int month, CancellationToken cancellationToken = default);
	Task<PeriodDto> ReopenAsync(int year, int month, CancellationToken cancellationToken = default);
}

public sealed class PeriodCloseService(QuorumDbContext db, ICurrentUser currentUser, IAuditLogger audit, TimeEntryEngine engine, TimeProvider clock) : IPeriodCloseService
{
	private sealed record WeekState(Guid PersonId, DateOnly WeekStart, TimesheetStatus Status, decimal Hours);

	private sealed record Loader(int Year, List<WeekState> Weeks, List<(Guid Id, string Name, DateOnly Hire, DateOnly? End)> People, List<PeriodClose> Closes, Dictionary<Guid, string> UserNames);

	private static void Check(int year, int month)
	{
		if (month is < 1 or > 12 || year is < 2000 or > 2100)
			throw new ValidationRuleException("Invalid period.");
	}

	private async Task<Loader> LoadAsync(int year, CancellationToken cancellationToken)
	{
		var first = HoursRules.WeekStartOf(new DateOnly(year, 1, 1));
		var last = new DateOnly(year, 12, 31);
		var weeks = await db.Set<Timesheet>().AsNoTracking().Where(t => t.WeekStart >= first && t.WeekStart <= last)
			.Select(t => new WeekState(t.PersonId, t.WeekStart, t.Status, t.Entries.Sum(e => (decimal?)e.Hours) ?? 0m))
			.ToListAsync(cancellationToken);
		// People who load hours: active, with an active user.
		var people = (await db.Set<Person>().AsNoTracking()
				.Where(p => p.IsActive && db.Set<User>().Any(u => u.PersonId == p.Id && u.IsActive))
				.Select(p => new { p.Id, Name = p.FirstName + " " + p.LastName, p.HireDate, p.TerminationDate })
				.ToListAsync(cancellationToken))
			.Select(p => (p.Id, p.Name, p.HireDate, p.TerminationDate)).ToList();
		var closes = await db.Set<PeriodClose>().AsNoTracking().Where(p => p.Year == year).ToListAsync(cancellationToken);
		var userIds = closes.Where(c => c.ClosedById != null).Select(c => c.ClosedById!.Value).Distinct().ToList();
		var userNames = await db.Set<User>().AsNoTracking().Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.DisplayName, cancellationToken);
		return new Loader(year, weeks, people, closes, userNames);
	}

	/// <summary>Weeks that touch the month and already started (they could have hours).</summary>
	private static List<DateOnly> WeeksOf(int year, int month, DateOnly today)
	{
		var first = new DateOnly(year, month, 1);
		var last = first.AddMonths(1).AddDays(-1);
		var weeks = new List<DateOnly>();
		for (var w = HoursRules.WeekStartOf(first); w <= last && w <= today; w = w.AddDays(7))
			weeks.Add(w);
		return weeks;
	}

	private static (PeriodDto Period, List<PeriodPendingDto> Pending) Build(Loader data, int month, DateOnly today)
	{
		var first = new DateOnly(data.Year, month, 1);
		var last = first.AddMonths(1).AddDays(-1);
		var weeks = WeeksOf(data.Year, month, today);
		var pending = new List<PeriodPendingDto>();
		int draft = 0, submitted = 0, approved = 0, missing = 0;
		foreach (var person in data.People.Where(p => p.Hire <= last && (p.End is null || p.End >= first)))
		{
			foreach (var week in weeks.Where(w => w.AddDays(6) >= person.Hire && (person.End is null || w <= person.End)))
			{
				var state = data.Weeks.FirstOrDefault(s => s.PersonId == person.Id && s.WeekStart == week);
				switch (state?.Status)
				{
					case TimesheetStatus.Approved:
						approved++;
						break;
					case TimesheetStatus.Submitted:
						submitted++;
						pending.Add(new PeriodPendingDto(person.Id, person.Name, week, TimesheetStates.Submitted, state.Hours));
						break;
					case TimesheetStatus.Draft or TimesheetStatus.Rejected:
						draft++;
						pending.Add(new PeriodPendingDto(person.Id, person.Name, week, state.Status.ToString(), state.Hours));
						break;
					default:
						missing++;
						pending.Add(new PeriodPendingDto(person.Id, person.Name, week, TimesheetStates.Missing, 0));
						break;
				}
			}
		}
		var close = data.Closes.FirstOrDefault(c => c.Month == month);
		var monthWeeks = data.Weeks.Where(w => w.WeekStart <= last && w.WeekStart.AddDays(6) >= first);
		var period = new PeriodDto(
			data.Year, month, close is { ReopenedAt: null }, close?.ClosedAt,
			close?.ClosedById is { } by ? data.UserNames.GetValueOrDefault(by) : null, close?.ReopenedAt,
			monthWeeks.Sum(w => w.Hours), draft, submitted, approved, missing);
		return (period, pending.OrderBy(p => p.PersonName).ThenBy(p => p.WeekStart).ToList());
	}

	public async Task<IReadOnlyList<PeriodDto>> ListAsync(int year, CancellationToken cancellationToken = default)
	{
		Check(year, 1);
		var data = await LoadAsync(year, cancellationToken);
		var today = await engine.TodayAsync(cancellationToken);
		return Enumerable.Range(1, 12).Select(m => Build(data, m, today).Period).ToList();
	}

	public async Task<PeriodSummaryDto> GetAsync(int year, int month, CancellationToken cancellationToken = default)
	{
		Check(year, month);
		var (period, pending) = Build(await LoadAsync(year, cancellationToken), month, await engine.TodayAsync(cancellationToken));
		return new PeriodSummaryDto(period, pending);
	}

	public async Task<PeriodDto> CloseAsync(int year, int month, CancellationToken cancellationToken = default)
	{
		Check(year, month);
		var close = await db.Set<PeriodClose>().FirstOrDefaultAsync(p => p.Year == year && p.Month == month, cancellationToken);
		if (close is { ReopenedAt: null })
			throw new QuorumException(ErrorCodes.Timesheets.PeriodAlreadyClosed, "The period is already closed.", 409);
		if (close is null)
		{
			close = new PeriodClose { Year = year, Month = month };
			db.Add(close);
		}
		close.ClosedAt = clock.GetUtcNow();
		close.ClosedById = currentUser.UserId;
		close.ReopenedAt = null;
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync("timesheets.closePeriod", nameof(PeriodClose), close.Id.ToString(), new { year, month }, cancellationToken);
		return (await GetAsync(year, month, cancellationToken)).Period;
	}

	public async Task<PeriodDto> ReopenAsync(int year, int month, CancellationToken cancellationToken = default)
	{
		Check(year, month);
		var close = await db.Set<PeriodClose>().FirstOrDefaultAsync(p => p.Year == year && p.Month == month && p.ReopenedAt == null, cancellationToken)
			?? throw new QuorumException(ErrorCodes.Timesheets.PeriodNotClosed, "The period is not closed.", 409);
		close.ReopenedAt = clock.GetUtcNow();
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync("timesheets.reopenPeriod", nameof(PeriodClose), close.Id.ToString(), new { year, month }, cancellationToken);
		return (await GetAsync(year, month, cancellationToken)).Period;
	}
}
