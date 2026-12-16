namespace Quorum.Contracts.Errors;

public static partial class ErrorCodes
{
	/// <summary>Hours module (timesheets, approvals, period close, import). The web translates them with Resources/TimeTracking.resx.</summary>
	public static class Timesheets
	{
		public const string NoPerson = "timesheets.noPerson";
		public const string FutureDate = "timesheets.futureDate";
		/// <summary>Args: max hours per day.</summary>
		public const string MaxHoursPerDay = "timesheets.maxHoursPerDay";
		public const string InvalidHours = "timesheets.invalidHours";
		public const string CommentRequired = "timesheets.commentRequired";
		public const string OvertimeCommentRequired = "timesheets.overtimeCommentRequired";
		public const string ProjectNotAllowed = "timesheets.projectNotAllowed";
		public const string ProjectClosed = "timesheets.projectClosed";
		public const string WorkItemMismatch = "timesheets.workItemMismatch";
		public const string ActivityInactive = "timesheets.activityInactive";
		public const string WeekLocked = "timesheets.weekLocked";
		public const string PeriodClosed = "timesheets.periodClosed";
		public const string InvalidStatus = "timesheets.invalidStatus";
		public const string ReasonRequired = "timesheets.reasonRequired";
		public const string NothingToFill = "timesheets.nothingToFill";
		public const string TimerNotRunning = "timesheets.timerNotRunning";
		public const string TimerRunning = "timesheets.timerRunning";
		public const string TimerTooShort = "timesheets.timerTooShort";
		public const string PeriodAlreadyClosed = "timesheets.periodAlreadyClosed";
		public const string PeriodNotClosed = "timesheets.periodNotClosed";
		public const string ImportEmpty = "timesheets.importEmpty";
		public const string ImportHasErrors = "timesheets.importHasErrors";
		public const string RequiredField = "timesheets.requiredField";
	}

	/// <summary>Per-row errors of the CSV import (they come in <c>ImportRowDto.Errors</c>).</summary>
	public static class TimesheetImport
	{
		public const string Columns = "timesheets.import.columns";
		public const string InvalidDate = "timesheets.import.invalidDate";
		public const string PersonNotFound = "timesheets.import.personNotFound";
		public const string PersonNotVisible = "timesheets.import.personNotVisible";
		public const string ProjectNotFound = "timesheets.import.projectNotFound";
		public const string TaskNotFound = "timesheets.import.taskNotFound";
		public const string ActivityNotFound = "timesheets.import.activityNotFound";
		public const string InvalidHours = "timesheets.import.invalidHours";
	}
}
