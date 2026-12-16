using Quorum.Contracts.Errors;
using Quorum.Model.Absences;

namespace Quorum.Services.Absences;

/// <summary>Allowance period of a type: from the first day of <c>AllowanceStartsMonth</c> of <see cref="Year"/> to the day before a year later.</summary>
public sealed record AllowancePeriod(int Year, DateOnly Start, DateOnly End)
{
	public bool Contains(DateOnly date) => Start <= date && date <= End;
}

/// <summary>A rule the request breaks: stable code and args for the localized text.</summary>
public sealed record AbsenceRuleViolation(string Code, params object[] Args)
{
	/// <summary>Text of the code in the current culture.</summary>
	public string Message => ErrorTexts.Format(Code, Args);

	public QuorumException ToException() => new(Code, 409, Args);
}

/// <summary>Everything the rules need to judge a request (gathered from the database by <see cref="AbsenceRequestService"/>).</summary>
/// <param name="Days">Days the request takes (working or calendar days depending on the type).</param>
/// <param name="UsedInPeriod">Approved + pending days of the same type in the allowance period (other requests).</param>
/// <param name="Available">Balance available before this request (null if the type has no allowance).</param>
/// <param name="Overlaps">There is another pending or approved request of the person on any of the days.</param>
public sealed record AbsenceRequestFacts(
	DateOnly StartDate,
	DateOnly EndDate,
	bool HalfDay,
	DateOnly Today,
	decimal Days,
	decimal UsedInPeriod,
	decimal? Available,
	bool Overlaps,
	bool HasAttachment);

/// <summary>Pure absence rules (no database): periods, day counting and request validation. Covered by unit tests.</summary>
public static class AbsenceRules
{
	/// <summary>Period that contains <paramref name="date"/>. Without <paramref name="startsMonth"/> it is the calendar year.</summary>
	public static AllowancePeriod PeriodFor(DateOnly date, int? startsMonth)
	{
		var month = startsMonth is >= 1 and <= 12 ? startsMonth.Value : 1;
		var year = date.Month >= month ? date.Year : date.Year - 1;
		return PeriodOfYear(year, month);
	}

	/// <summary>Period whose balance year is <paramref name="year"/>.</summary>
	public static AllowancePeriod PeriodOfYear(int year, int? startsMonth)
	{
		var month = startsMonth is >= 1 and <= 12 ? startsMonth.Value : 1;
		var start = new DateOnly(year, month, 1);
		return new AllowancePeriod(year, start, start.AddYears(1).AddDays(-1));
	}

	public static decimal CalendarDays(DateOnly start, DateOnly end) => end < start ? 0 : end.DayNumber - start.DayNumber + 1;

	/// <summary>Half day: 0.5 if the day counts, otherwise 0.</summary>
	public static decimal ApplyHalfDay(decimal days, bool halfDay) => halfDay ? Math.Min(days, 0.5m) : days;

	/// <summary>Available = allowance + carried over + adjustments - approved - pending.</summary>
	public static decimal Available(decimal allowance, decimal carried, decimal adjustments, decimal approved, decimal pending) =>
		allowance + carried + adjustments - approved - pending;

	/// <summary>First rule broken by the request, in the order the user would fix them; null if it is valid.</summary>
	public static AbsenceRuleViolation? Validate(AbsenceType type, AbsenceRequestFacts facts)
	{
		if (!type.IsActive)
			return new(ErrorCodes.Absences.TypeInactive);
		if (facts.EndDate < facts.StartDate)
			return new(ErrorCodes.Absences.InvalidRange);
		if (facts.HalfDay && (!type.AllowHalfDay || facts.StartDate != facts.EndDate))
			return new(ErrorCodes.Absences.HalfDayNotAllowed);
		if (facts.StartDate < facts.Today && !type.AllowPastDates)
			return new(ErrorCodes.Absences.PastDatesNotAllowed);
		if (facts.Days <= 0)
			return new(ErrorCodes.Absences.NoWorkingDays);
		if (type.MaxConsecutiveDays is { } maxConsecutive && facts.Days > maxConsecutive)
			return new(ErrorCodes.Absences.MaxConsecutiveDaysExceeded, maxConsecutive);
		if (type.MaxDaysPerYear is { } maxYear && facts.UsedInPeriod + facts.Days > maxYear)
			return new(ErrorCodes.Absences.MaxDaysPerYearExceeded, maxYear, facts.UsedInPeriod);
		if (facts.Available is { } available && facts.Days > available)
			return new(ErrorCodes.Absences.InsufficientBalance, available);
		if (facts.Overlaps)
			return new(ErrorCodes.Absences.Overlap);
		if (type.RequiresAttachment && !facts.HasAttachment)
			return new(ErrorCodes.Absences.AttachmentRequired);
		return null;
	}

	/// <summary>The requester can cancel while pending, or an approved one that has not started yet.</summary>
	public static bool CanCancel(AbsenceStatus status, DateOnly startDate, DateOnly today) =>
		status == AbsenceStatus.Pending || (status == AbsenceStatus.Approved && startDate > today);

	/// <summary>Days to carry over to the next year: what is left (never negative), capped by <paramref name="maxDays"/>.</summary>
	public static decimal CarryOver(decimal remaining, decimal? maxDays)
	{
		var left = Math.Max(0, remaining);
		return maxDays is { } max ? Math.Min(left, Math.Max(0, max)) : left;
	}
}
