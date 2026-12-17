using Quorum.Contracts.Common;

namespace Quorum.Contracts.TimeTracking;

/// <summary>Week status (same names as the model): Draft, Submitted, Approved, Rejected.</summary>
public static class TimesheetStates
{
	public const string Draft = "Draft";
	public const string Submitted = "Submitted";
	public const string Approved = "Approved";
	public const string Rejected = "Rejected";
	/// <summary>Only in period summaries: the person has no week at all.</summary>
	public const string Missing = "Missing";
}

/// <summary>Day kind for the grid marks: Working, HalfDay, NonWorking (weekend), Holiday, Absence, OutOfContract.</summary>
public static class DayKinds
{
	public const string Working = "Working";
	public const string HalfDay = "HalfDay";
	public const string NonWorking = "NonWorking";
	public const string Holiday = "Holiday";
	public const string Absence = "Absence";
	public const string OutOfContract = "OutOfContract";
}

/// <summary>A grid row: project + work item, or project + activity (both optional).</summary>
public class TimeRowKey
{
	public Guid ProjectId { get; set; }
	public Guid? WorkItemId { get; set; }
	public Guid? ActivityTypeId { get; set; }
}

/// <param name="ExpectedHours">Hours to log that day: the workday minus <paramref name="AbsenceHours"/> (0 on weekends).</param>
/// <param name="Detail">Name of the holiday or of the absence type.</param>
/// <param name="LoggedHours">Worked hours: logged in projects and activities (absences are never logged).</param>
/// <param name="AbsenceHours">Hours of the workday covered by a holiday or an approved absence (workday, half workday or 0).</param>
public sealed record WeekDayDto(
	DateOnly Date,
	string Kind,
	decimal ExpectedHours,
	string? Detail,
	bool IsFuture,
	bool IsClosed,
	decimal LoggedHours,
	bool IsIncomplete,
	decimal AbsenceHours = 0m);

public sealed record WeekCellDto(DateOnly Date, decimal Hours, string? Comment, Guid? EntryId);

public sealed record WeekRowDto(
	Guid ProjectId,
	string ProjectCode,
	string ProjectName,
	string? ProjectColor,
	bool ProjectIsInternal,
	Guid? WorkItemId,
	string? WorkItemKey,
	string? WorkItemTitle,
	string? WorkItemUrl,
	string? WorkItemSource,
	Guid? ActivityTypeId,
	string? ActivityName,
	string? ActivityColor,
	bool ActivityRequiresComment,
	bool IsPinned,
	IReadOnlyList<WeekCellDto> Cells)
{
	public decimal Total => Cells.Sum(c => c.Hours);
}

public sealed record WeekGridDto(
	Guid PersonId,
	string PersonName,
	DateOnly WeekStart,
	Guid? TimesheetId,
	string Status,
	string? RejectionReason,
	DateTimeOffset? SubmittedAt,
	DateTimeOffset? DecidedAt,
	string? DecidedByName,
	bool CanEdit,
	string? LockReason,
	decimal WorkdayHours,
	decimal ExpectedHours,
	decimal TotalHours,
	decimal MaxHoursPerDay,
	bool AllowFutureDays,
	DateOnly Today,
	IReadOnlyList<WeekDayDto> Days,
	IReadOnlyList<WeekRowDto> Rows)
{
	/// <summary>Hours of the week covered by holidays and approved absences (not logged, discounted from <see cref="ExpectedHours"/>).</summary>
	public decimal AbsenceHours => Days.Sum(d => d.AbsenceHours);
}

public sealed class SaveCellRequest : TimeRowKey
{
	public DateOnly Date { get; set; }

	/// <summary>0 deletes the cell.</summary>
	public decimal Hours { get; set; }
	public string? Comment { get; set; }
}

public sealed record SaveCellResponse(WeekCellDto Cell, decimal DayTotal, string Status);

public sealed class WeekRowRequest : TimeRowKey
{
	public DateOnly WeekStart { get; set; }
}

public sealed class PinRowRequest : TimeRowKey
{
	public bool Pinned { get; set; }
}

public sealed class WeekRequest
{
	public DateOnly WeekStart { get; set; }
}

public sealed class FillDayRequest : TimeRowKey
{
	public DateOnly Date { get; set; }
	public string? Comment { get; set; }
}

public sealed record WeekActionResult(int Affected);

public sealed record RecentRowDto(
	Guid ProjectId,
	string ProjectCode,
	string ProjectName,
	Guid? WorkItemId,
	string? WorkItemKey,
	string? WorkItemTitle,
	Guid? ActivityTypeId,
	string? ActivityName,
	bool IsPinned,
	DateOnly LastDate);

public sealed record ProjectOptionDto(Guid Id, string Code, string Name, bool IsInternal, string? Color);

public sealed record ActivityOptionDto(Guid Id, string Name, bool RequiresComment, string? Color);

public sealed record EntryOptionsDto(IReadOnlyList<ProjectOptionDto> Projects, IReadOnlyList<ActivityOptionDto> Activities);

public sealed record MonthDayDto(DateOnly Date, string Kind, decimal ExpectedHours, decimal LoggedHours, string? Detail, string? WeekStatus, bool IsFuture, decimal AbsenceHours = 0m);

public sealed record MonthCalendarDto(int Year, int Month, decimal ExpectedHours, decimal LoggedHours, bool IsClosed, IReadOnlyList<MonthDayDto> Days)
{
	/// <summary>Hours of the month covered by holidays and approved absences.</summary>
	public decimal AbsenceHours => Days.Sum(d => d.AbsenceHours);
}

public sealed record TimerDto(
	Guid ProjectId,
	string ProjectName,
	Guid? WorkItemId,
	string? WorkItemTitle,
	Guid? ActivityTypeId,
	string? ActivityName,
	DateTimeOffset StartedAt,
	long ElapsedSeconds,
	bool IsPaused,
	string? Comment,
	DateTimeOffset ServerNow);

public sealed class StartTimerRequest : TimeRowKey
{
	public string? Comment { get; set; }
}

public sealed class StopTimerRequest
{
	/// <summary>True: discard without logging hours.</summary>
	public bool Discard { get; set; }
	public string? Comment { get; set; }
}

public sealed record StopTimerResponse(decimal HoursAdded, DateOnly Date);

/// <param name="LoggedHours">Worked hours of the week.</param>
/// <param name="ExpectedHours">Hours to log: workday of the working days minus <paramref name="AbsenceHours"/>.</param>
/// <param name="MissingHours">Missing hours of the past working days only.</param>
/// <param name="AbsenceHours">Hours covered by holidays and approved absences.</param>
public sealed record MyWeekSummaryDto(
	DateOnly WeekStart,
	string Status,
	decimal LoggedHours,
	decimal ExpectedHours,
	decimal MissingHours,
	IReadOnlyList<DateOnly> IncompleteDates,
	string? RejectionReason,
	DateOnly? PendingPreviousWeek,
	decimal AbsenceHours = 0m);

/// <param name="TotalHours">Worked hours of the week.</param>
/// <param name="ExpectedHours">Hours the person had to log that week (absences discounted).</param>
/// <param name="AbsenceHours">Hours covered by holidays and approved absences.</param>
public sealed record TimesheetSummaryDto(
	Guid Id,
	Guid PersonId,
	string PersonName,
	DateOnly WeekStart,
	string Status,
	decimal TotalHours,
	DateTimeOffset? SubmittedAt,
	string? RejectionReason,
	DateTimeOffset? DecidedAt,
	string? DecidedByName,
	decimal ExpectedHours = 0m,
	decimal AbsenceHours = 0m);

public sealed record PendingApprovalsDto(int Count, IReadOnlyList<TimesheetSummaryDto> Latest);

public sealed class TimesheetQuery : PageQuery
{
	/// <summary>Draft, Submitted, Approved, Rejected (null = all but Draft).</summary>
	public string? Status { get; set; }
	public Guid? PersonId { get; set; }
	public DateOnly? From { get; set; }
	public DateOnly? To { get; set; }
}

public sealed class RejectTimesheetRequest
{
	public string Reason { get; set; } = string.Empty;
}

public sealed class BatchDecisionRequest
{
	public List<Guid> Ids { get; set; } = [];

	/// <summary>Required to reject.</summary>
	public string? Reason { get; set; }
}

public sealed record BatchItemError(Guid Id, string Code);

public sealed record BatchDecisionResult(int Processed, IReadOnlyList<BatchItemError> Errors);

/// <param name="LoggedHours">Worked hours with a date in the month (a week that spans two months splits its hours).</param>
/// <param name="MissingWeeks">Weeks without a timesheet that had hours to log (weeks of vacation or holidays only are not missing).</param>
/// <param name="ExpectedHours">Hours the people who log hours had to log in the month (absences discounted).</param>
/// <param name="AbsenceHours">Hours of the month covered by holidays and approved absences.</param>
public sealed record PeriodDto(
	int Year,
	int Month,
	bool IsClosed,
	DateTimeOffset? ClosedAt,
	string? ClosedByName,
	DateTimeOffset? ReopenedAt,
	decimal LoggedHours,
	int DraftWeeks,
	int SubmittedWeeks,
	int ApprovedWeeks,
	int MissingWeeks,
	decimal ExpectedHours = 0m,
	decimal AbsenceHours = 0m);

public sealed record PeriodPendingDto(Guid PersonId, string PersonName, DateOnly WeekStart, string Status, decimal Hours);

public sealed record PeriodSummaryDto(PeriodDto Period, IReadOnlyList<PeriodPendingDto> Pending);

public sealed class ImportHoursRequest
{
	/// <summary>CSV text (separator ';' or ','), with header: Date;Person;Project;Task;Activity;TimeTracking;Comment.</summary>
	public string Content { get; set; } = string.Empty;
}

public sealed record ImportRowDto(
	int Line,
	DateOnly? Date,
	string? Person,
	string? Project,
	string? Task,
	string? Activity,
	decimal? Hours,
	string? Comment,
	IReadOnlyList<string> Errors);

public sealed record ImportResultDto(int TotalRows, int ValidRows, int ErrorRows, bool Imported, int ImportedRows, IReadOnlyList<ImportRowDto> Rows);

/// <summary>Timer of the current user (null = no timer).</summary>
public sealed record TimerStateDto(TimerDto? Timer);
