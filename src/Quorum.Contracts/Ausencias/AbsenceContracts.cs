using Quorum.Contracts.Comun;

namespace Quorum.Contracts.Ausencias;

/// <summary>Request statuses as sent over the wire (AbsenceStatus names).</summary>
public static class AbsenceStatuses
{
	public const string Pending = "Pending";
	public const string Approved = "Approved";
	public const string Rejected = "Rejected";
	public const string Cancelled = "Cancelled";
}

public sealed class AbsenceTypeDto
{
	public Guid Id { get; set; }
	public string Name { get; set; } = string.Empty;
	public bool IsPaid { get; set; } = true;
	public bool RequiresAttachment { get; set; }
	public int? MaxConsecutiveDays { get; set; }
	public int? MaxDaysPerYear { get; set; }
	public decimal? AnnualAllowanceDays { get; set; }

	/// <summary>Month (1..12) when the allowance period starts (for example 5 = vacation period from May to April). Null = January.</summary>
	public int? AllowanceStartsMonth { get; set; }
	public bool CountsWorkingDaysOnly { get; set; } = true;
	public bool AllowHalfDay { get; set; }
	public bool AllowPastDates { get; set; }
	public string? HelperMessage { get; set; }
	public string? Color { get; set; }
	public bool IsActive { get; set; } = true;
}

/// <summary>Balance of one type for the period that contains a date.</summary>
/// <param name="PeriodYear">Year of the balance (the period starts in AllowanceStartsMonth of that year).</param>
/// <param name="Available">Allowance + carried over + adjustments - approved - pending.</param>
public sealed record AbsenceBalanceSummaryDto(
	Guid AbsenceTypeId,
	string TypeName,
	string? Color,
	int PeriodYear,
	DateOnly PeriodStart,
	DateOnly PeriodEnd,
	decimal AllowanceDays,
	decimal CarriedOverDays,
	decimal AdjustmentDays,
	decimal ApprovedDays,
	decimal PendingDays,
	decimal Available);

public sealed record AbsenceRequestDto(
	Guid Id,
	Guid PersonId,
	string PersonName,
	Guid AbsenceTypeId,
	string TypeName,
	string? TypeColor,
	DateOnly StartDate,
	DateOnly EndDate,
	bool HalfDay,
	decimal Days,
	string? Comment,
	Guid? AttachmentFileId,
	string? AttachmentName,
	string Status,
	string? DecidedByName,
	DateTimeOffset? DecidedAt,
	string? DecisionComment,
	DateTimeOffset CreatedAt,
	bool CanCancel);

public sealed class AbsenceRequestQuery : PageQuery
{
	public string? Status { get; set; }
	public int? Year { get; set; }
}

public sealed class CreateAbsenceRequest
{
	public Guid AbsenceTypeId { get; set; }
	public DateOnly StartDate { get; set; }
	public DateOnly EndDate { get; set; }
	public bool HalfDay { get; set; }
	public string? Comment { get; set; }

	/// <summary>File uploaded with POST api/absences/attachments.</summary>
	public Guid? AttachmentFileId { get; set; }
}

/// <summary>Live calculation of a request before sending it.</summary>
public sealed class AbsencePreviewRequest
{
	public Guid AbsenceTypeId { get; set; }
	public DateOnly StartDate { get; set; }
	public DateOnly EndDate { get; set; }
	public bool HalfDay { get; set; }
}

/// <param name="Days">Days the request would take (working or calendar days depending on the type).</param>
/// <param name="Available">Balance available before the request (null if the type has no allowance).</param>
/// <param name="ErrorCode">First rule the request breaks (null = valid).</param>
public sealed record AbsencePreviewDto(decimal Days, decimal? Available, string? ErrorCode, string? ErrorMessage, IReadOnlyList<string> ErrorArgs);

public sealed record UploadedFileDto(Guid Id, string Name, string ContentType, long Size);

/// <summary>Request awaiting a decision, with the teammates absent on the same days.</summary>
public sealed record AbsenceApprovalItemDto(AbsenceRequestDto Request, IReadOnlyList<AbsenceOverlapDto> Overlaps);

public sealed record AbsenceOverlapDto(Guid PersonId, string PersonName, string TypeName, DateOnly StartDate, DateOnly EndDate, string Status);

public sealed class AbsenceApprovalQuery : PageQuery
{
	/// <summary>Pending (default), Approved, Rejected, Cancelled or All.</summary>
	public string? Status { get; set; }
}

public sealed class DecideAbsencesRequest
{
	public List<Guid> Ids { get; set; } = [];
	public bool Approve { get; set; }
	public string? Comment { get; set; }
}

public sealed record AbsenceDecisionFailureDto(Guid Id, string Code, string Message);

public sealed record AbsenceDecisionResultDto(int Succeeded, IReadOnlyList<AbsenceDecisionFailureDto> Failures);

/// <summary>Home widget: what the user has to do or knows about absences.</summary>
public sealed record AbsenceHomeSummaryDto(int ToApprove, int MyPending, AbsenceRequestDto? NextAbsence, bool CanApprove);

public sealed record TeamCalendarDto(
	int Year,
	int Month,
	IReadOnlyList<DayOfWeek> WorkWeek,
	IReadOnlyList<HolidayDto> Holidays,
	IReadOnlyList<TeamCalendarRowDto> People,
	IReadOnlyList<LookupItem> Teams,
	IReadOnlyList<AbsenceTypeLegendDto> Types);

public sealed record AbsenceTypeLegendDto(Guid Id, string Name, string? Color);

public sealed record TeamCalendarRowDto(Guid PersonId, string PersonName, string? Province, IReadOnlyList<TeamCalendarAbsenceDto> Absences);

public sealed record TeamCalendarAbsenceDto(Guid Id, Guid AbsenceTypeId, string TypeName, string? Color, DateOnly StartDate, DateOnly EndDate, bool HalfDay, string Status);

public sealed record AbsenceBalanceRowDto(
	Guid? Id,
	Guid PersonId,
	string PersonName,
	decimal AllowanceDays,
	decimal CarriedOverDays,
	decimal AdjustmentDays,
	decimal ApprovedDays,
	decimal PendingDays,
	decimal Available,
	string? Notes);

public sealed class AbsenceBalanceQuery : PageQuery
{
	public Guid AbsenceTypeId { get; set; }
	public int Year { get; set; }
}

/// <summary>Loads the allowance of a type and year for every active person.</summary>
public sealed class BulkAllowanceRequest
{
	public Guid AbsenceTypeId { get; set; }
	public int Year { get; set; }
	public decimal AllowanceDays { get; set; }

	/// <summary>True: also overwrites balances already loaded. False: only creates the missing ones.</summary>
	public bool Overwrite { get; set; }
}

/// <summary>Closes a year: what is left of each person becomes the carried over days of the next year.</summary>
public sealed class CarryOverRequest
{
	public Guid AbsenceTypeId { get; set; }
	public int FromYear { get; set; }

	/// <summary>Maximum days to carry over per person (null = all of it).</summary>
	public decimal? MaxDays { get; set; }
}

public sealed class BalanceAdjustmentRequest
{
	public Guid PersonId { get; set; }
	public Guid AbsenceTypeId { get; set; }
	public int Year { get; set; }
	public decimal Days { get; set; }
	public string Note { get; set; } = string.Empty;
}

public sealed record BalanceAdjustmentDto(Guid Id, decimal Days, string Note, DateTimeOffset CreatedAt, string? CreatedByName);

public sealed record BulkOperationResultDto(int Created, int Updated);

public sealed class HolidayDto
{
	public Guid Id { get; set; }
	public DateOnly Date { get; set; }
	public string Name { get; set; } = string.Empty;

	/// <summary>Null = national holiday.</summary>
	public string? Province { get; set; }
}

public sealed record HolidayImportResultDto(int Year, int Added, int Skipped);

/// <summary>Argentine provinces (for provincial holidays and the person's province).</summary>
public static class ArgentineProvinces
{
	public static readonly IReadOnlyList<string> All =
	[
		"Buenos Aires", "Ciudad Autónoma de Buenos Aires", "Catamarca", "Chaco", "Chubut", "Córdoba", "Corrientes", "Entre Ríos", "Formosa", "Jujuy",
		"La Pampa", "La Rioja", "Mendoza", "Misiones", "Neuquén", "Río Negro", "Salta", "San Juan", "San Luis", "Santa Cruz", "Santa Fe",
		"Santiago del Estero", "Tierra del Fuego", "Tucumán",
	];
}
