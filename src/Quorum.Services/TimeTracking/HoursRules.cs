using Quorum.Contracts.Errors;
using Quorum.Contracts.TimeTracking;
using Quorum.Model.TimeTracking;
using Quorum.Model.Settings;

namespace Quorum.Services.TimeTracking;

/// <summary>Everything the entry rules need to judge one cell (built by <see cref="TimeEntryEngine"/>; pure so it is unit tested).</summary>
/// <param name="NewCellHours">Hours the cell would have after the change (0 = delete).</param>
/// <param name="OtherHoursSameDay">Hours of the same person and day in other cells.</param>
/// <param name="ExpectedHours">Expected hours of the day (workday, half or 0); used by RequireCommentOnOvertime.</param>
/// <param name="WeekStatus">Status of the week (null = it does not exist yet).</param>
public sealed record EntryRuleInput(
	DateOnly Date,
	DateOnly Today,
	decimal NewCellHours,
	decimal OtherHoursSameDay,
	string? Comment,
	TimeEntryRules Rules,
	decimal ExpectedHours,
	bool ActivityRequiresComment,
	TimesheetStatus? WeekStatus,
	bool PeriodClosed,
	bool ProjectAllowed,
	bool ProjectClosed);

/// <summary>A broken rule: stable code (ErrorCodes.Timesheets) and its arguments.</summary>
public sealed record RuleViolation(string Code, int StatusCode, params object[] Args)
{
	public QuorumException ToException() => new(Code, "Time entry rule broken: " + Code, StatusCode, Args);
}

/// <summary>Hours module rules that do not need the database.</summary>
public static class HoursRules
{
	/// <summary>Monday of the week of <paramref name="date"/>.</summary>
	public static DateOnly WeekStartOf(DateOnly date) => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));

	/// <summary>Today in the company time zone (UTC if the zone is unknown).</summary>
	public static DateOnly LocalToday(DateTimeOffset utcNow, string? timezone) => DateOnly.FromDateTime(LocalNow(utcNow, timezone).DateTime);

	public static DateTimeOffset LocalNow(DateTimeOffset utcNow, string? timezone)
	{
		if (string.IsNullOrWhiteSpace(timezone))
			return utcNow;
		try
		{
			return TimeZoneInfo.ConvertTime(utcNow, TimeZoneInfo.FindSystemTimeZoneById(timezone));
		}
		catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
		{
			return utcNow;
		}
	}

	/// <summary>
	/// Timer seconds to hours, rounded to the nearest quarter of an hour (7.5 minutes or more go up). Anything from one minute that
	/// rounds to 0 counts as a quarter; less than a minute is 0.
	/// </summary>
	public static decimal RoundTimer(long seconds)
	{
		if (seconds < 60)
			return 0m;
		var quarters = Math.Round(seconds / 900m, MidpointRounding.AwayFromZero);
		return Math.Max(1m, quarters) * HoursFormat.Step;
	}

	/// <summary>Elapsed seconds of a timer at <paramref name="now"/>.</summary>
	public static long Elapsed(RunningTimer timer, DateTimeOffset now) =>
		timer.AccumulatedSeconds + (timer.PausedAt is null ? Math.Max(0L, (long)(now - timer.StartedAt).TotalSeconds) : 0L);

	/// <summary>A week can be edited by its owner: it does not exist, it is Draft or Rejected, or Approved when the company does not lock it.</summary>
	public static bool IsWeekEditable(TimesheetStatus? status, TimeEntryRules rules) => status switch
	{
		null or TimesheetStatus.Draft or TimesheetStatus.Rejected => true,
		TimesheetStatus.Approved => !rules.LockAfterApproval,
		_ => false,
	};

	/// <summary>First broken rule, or null if the change is allowed. Deleting (0 hours) only checks locks.</summary>
	public static RuleViolation? Evaluate(EntryRuleInput i)
	{
		if (i.PeriodClosed)
			return new RuleViolation(ErrorCodes.Timesheets.PeriodClosed, 409);
		if (!IsWeekEditable(i.WeekStatus, i.Rules))
			return new RuleViolation(ErrorCodes.Timesheets.WeekLocked, 409);
		if (i.NewCellHours == 0)
			return null;
		if (!HoursFormat.IsValid(i.NewCellHours))
			return new RuleViolation(ErrorCodes.Timesheets.InvalidHours, 400);
		if (!i.Rules.AllowFutureDays && i.Date > i.Today)
			return new RuleViolation(ErrorCodes.Timesheets.FutureDate, 400);
		if (i.ProjectClosed)
			return new RuleViolation(ErrorCodes.Timesheets.ProjectClosed, 400);
		if (!i.ProjectAllowed)
			return new RuleViolation(ErrorCodes.Timesheets.ProjectNotAllowed, 403);
		var hasComment = !string.IsNullOrWhiteSpace(i.Comment);
		if (i.ActivityRequiresComment && !hasComment)
			return new RuleViolation(ErrorCodes.Timesheets.CommentRequired, 400);
		var dayTotal = i.OtherHoursSameDay + i.NewCellHours;
		if (dayTotal > i.Rules.MaxHoursPerDay)
			return new RuleViolation(ErrorCodes.Timesheets.MaxHoursPerDay, 400, i.Rules.MaxHoursPerDay);
		if (i.Rules.RequireCommentOnOvertime && dayTotal > i.ExpectedHours && !hasComment)
			return new RuleViolation(ErrorCodes.Timesheets.OvertimeCommentRequired, 400);
		return null;
	}

	/// <summary>Contract name of a calendar day kind.</summary>
	public static string DayKind(DayType type) => type switch
	{
		DayType.Working => DayKinds.Working,
		DayType.HalfDay => DayKinds.HalfDay,
		DayType.Holiday => DayKinds.Holiday,
		DayType.Absence => DayKinds.Absence,
		DayType.OutOfContract => DayKinds.OutOfContract,
		_ => DayKinds.NonWorking,
	};

	/// <summary>Working days (up to <paramref name="until"/>) with fewer hours than expected.</summary>
	public static IReadOnlyList<DateOnly> IncompleteDays(PersonCalendar calendar, IReadOnlyDictionary<DateOnly, decimal> hoursByDay, DateOnly until) =>
		calendar.Days
			.Where(d => d.IsWorking && d.Date <= until && hoursByDay.GetValueOrDefault(d.Date) < d.ExpectedHours)
			.Select(d => d.Date)
			.ToList();
}
