namespace Quorum.Contracts.Errores;

public static partial class ErrorCodes
{
	/// <summary>Absences module. The web translates them with Resources/Ausencias.resx (key: code with dots replaced by underscores).</summary>
	public static class Absences
	{
		public const string TypeInactive = "absences.typeInactive";
		public const string TypeNameDuplicated = "absences.typeNameDuplicated";
		public const string TypeInUse = "absences.typeInUse";
		public const string InvalidRange = "absences.invalidRange";
		public const string HalfDayNotAllowed = "absences.halfDayNotAllowed";
		public const string PastDatesNotAllowed = "absences.pastDatesNotAllowed";
		public const string NoWorkingDays = "absences.noWorkingDays";
		/// <summary>Args: maximum consecutive days.</summary>
		public const string MaxConsecutiveDaysExceeded = "absences.maxConsecutiveDaysExceeded";
		/// <summary>Args: maximum days per year, days already used.</summary>
		public const string MaxDaysPerYearExceeded = "absences.maxDaysPerYearExceeded";
		/// <summary>Args: available days.</summary>
		public const string InsufficientBalance = "absences.insufficientBalance";
		public const string Overlap = "absences.overlap";
		public const string AttachmentRequired = "absences.attachmentRequired";
		public const string AttachmentInvalid = "absences.attachmentInvalid";
		public const string AttachmentTooLarge = "absences.attachmentTooLarge";
		public const string NoPerson = "absences.noPerson";
		public const string NotPending = "absences.notPending";
		public const string CannotCancel = "absences.cannotCancel";
		public const string RejectionCommentRequired = "absences.rejectionCommentRequired";
		public const string HolidayDuplicated = "absences.holidayDuplicated";
		public const string NoHolidaysForYear = "absences.noHolidaysForYear";
		public const string TypeWithoutAllowance = "absences.typeWithoutAllowance";
	}
}
