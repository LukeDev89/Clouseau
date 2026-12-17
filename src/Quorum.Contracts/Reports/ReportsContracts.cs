using Quorum.Contracts.Common;
using Refit;

namespace Quorum.Contracts.Reports;

/// <summary>RAG status codes used by the DTOs (same names as the model enum).</summary>
public static class RagStatusCodes
{
	public const string Green = "Green";
	public const string Amber = "Amber";
	public const string Red = "Red";

	public static IReadOnlyList<string> All { get; } = [Green, Amber, Red];

	public static bool IsValid(string? status) => status is not null && All.Contains(status, StringComparer.Ordinal);
}

// ---------------------------------------------------------------- RAG factors

public sealed class RagFactorDto
{
	public Guid Id { get; set; }
	public string Name { get; set; } = string.Empty;
	public string? Description { get; set; }

	/// <summary>Automatic or Manual.</summary>
	public string Kind { get; set; } = "Manual";

	/// <summary>HoursDeviation, ContractConsumption, SprintProgress, Margin or OverdueItems (automatic factors only).</summary>
	public string? MetricCode { get; set; }
	public decimal? AmberThreshold { get; set; }
	public decimal? RedThreshold { get; set; }
	public decimal Weight { get; set; } = 1;
	public bool IsActive { get; set; } = true;
	public int Order { get; set; }
}

public sealed class SaveRagFactorRequest
{
	public string Name { get; set; } = string.Empty;
	public string? Description { get; set; }
	public string Kind { get; set; } = "Manual";
	public string? MetricCode { get; set; }
	public decimal? AmberThreshold { get; set; }
	public decimal? RedThreshold { get; set; }
	public decimal Weight { get; set; } = 1;
	public bool IsActive { get; set; } = true;
	public int Order { get; set; }
}

// ---------------------------------------------------------------- RAG reports

public sealed class RagReportItemDto
{
	public Guid FactorId { get; set; }
	public string FactorName { get; set; } = string.Empty;
	public string? FactorDescription { get; set; }
	public string Kind { get; set; } = "Manual";
	public string? MetricCode { get; set; }
	public decimal? AmberThreshold { get; set; }
	public decimal? RedThreshold { get; set; }
	public decimal Weight { get; set; }
	public string Status { get; set; } = RagStatusCodes.Green;

	/// <summary>Metric value (percentage points, or item count for OverdueItems). Null for manual factors or without data.</summary>
	public decimal? Value { get; set; }

	/// <summary>False when an automatic factor could not be computed (no budget, no estimates, no contract hours...): it does not count.</summary>
	public bool HasData { get; set; } = true;
	public string? Comment { get; set; }
}

public sealed class RagReportDto
{
	public Guid? Id { get; set; }
	public Guid ProjectId { get; set; }
	public string ProjectCode { get; set; } = string.Empty;
	public string ProjectName { get; set; } = string.Empty;
	public string? ClientName { get; set; }
	public string? ManagerName { get; set; }
	public DateOnly WeekStart { get; set; }

	/// <summary>Date used for the automatic metrics (end of the week or today if the week is in progress).</summary>
	public DateOnly ReferenceDate { get; set; }
	public string ComputedStatus { get; set; } = RagStatusCodes.Green;
	public string OverallStatus { get; set; } = RagStatusCodes.Green;
	public bool IsOverridden { get; set; }
	public string? OverrideReason { get; set; }
	public string? Summary { get; set; }
	public string? Achievements { get; set; }
	public string? Risks { get; set; }
	public string? NextSteps { get; set; }
	public string? AuthorName { get; set; }
	public DateTimeOffset? PublishedAt { get; set; }
	public Guid? PostId { get; set; }

	/// <summary>False: draft computed on the fly (nothing saved yet for that week).</summary>
	public bool IsSaved { get; set; }
	public bool CanEdit { get; set; }
	public List<RagReportItemDto> Items { get; set; } = [];
}

public sealed class SaveRagItemRequest
{
	public Guid FactorId { get; set; }

	/// <summary>Only used for manual factors (automatic ones are always recomputed).</summary>
	public string? Status { get; set; }
	public string? Comment { get; set; }
}

public sealed class SaveRagReportRequest
{
	/// <summary>Null = no override (overall = computed).</summary>
	public string? OverrideStatus { get; set; }

	/// <summary>Required when <see cref="OverrideStatus"/> differs from the computed status.</summary>
	public string? OverrideReason { get; set; }
	public string? Summary { get; set; }
	public string? Achievements { get; set; }
	public string? Risks { get; set; }
	public string? NextSteps { get; set; }
	public List<SaveRagItemRequest> Items { get; set; } = [];
}

public sealed record RagHistoryPointDto(DateOnly WeekStart, string OverallStatus, string ComputedStatus, bool IsOverridden, bool IsPublished);

public sealed record RagPublishResultDto(DateTimeOffset PublishedAt, Guid? PostId, int NotifiedUsers);

public sealed class RagPortfolioQuery
{
	public Guid? ClientId { get; set; }
	public Guid? ManagerPersonId { get; set; }

	/// <summary>Current RAG status (Green, Amber, Red) or "None" (no report yet).</summary>
	public string? RagStatus { get; set; }

	/// <summary>Project status (Planned, Active, OnHold, Closed). Null = all but Closed.</summary>
	public string? ProjectStatus { get; set; }
	public string? Search { get; set; }
}

/// <summary>Trend against the previous report: Improving, Worsening, Stable, New (single report) or None.</summary>
public sealed record RagPortfolioItemDto(
	Guid ProjectId,
	string Code,
	string Name,
	string? ClientName,
	string? ManagerName,
	string ProjectStatus,
	DateOnly? LastWeekStart,
	string? CurrentStatus,
	string? PreviousStatus,
	string Trend,
	bool IsPublished,
	IReadOnlyList<RagHistoryPointDto> Recent);

public sealed record RagPortfolioDto(IReadOnlyList<RagPortfolioItemDto> Items, int Green, int Amber, int Red, int WithoutReport);

// ---------------------------------------------------------------- Operating costs

public sealed record OverheadCostDto(Guid Id, DateOnly Month, string Category, string? Description, decimal Amount, string Currency, Guid? ProjectId, string? ProjectName);

public sealed class OverheadCostQuery : PageQuery
{
	[Query(Format = "yyyy-MM-dd")]
	public DateOnly? From { get; set; }

	[Query(Format = "yyyy-MM-dd")]
	public DateOnly? To { get; set; }
	public Guid? ProjectId { get; set; }

	/// <summary>True: only general costs; false: only project costs; null: both.</summary>
	public bool? General { get; set; }
}

public sealed class SaveOverheadCostRequest
{
	/// <summary>Any day of the month (it is stored as the first day).</summary>
	public DateOnly Month { get; set; }
	public string Category { get; set; } = string.Empty;
	public string? Description { get; set; }
	public decimal Amount { get; set; }
	public string Currency { get; set; } = "ARS";

	/// <summary>Null = general cost (spread across projects by hours).</summary>
	public Guid? ProjectId { get; set; }
}

// ---------------------------------------------------------------- Report filters

/// <summary>Common filter of the reports. Months are inclusive (From and To are normalized to whole months where the report is monthly).</summary>
public sealed class ReportQuery
{
	[Query(Format = "yyyy-MM-dd")]
	public DateOnly From { get; set; }

	[Query(Format = "yyyy-MM-dd")]
	public DateOnly To { get; set; }
	public Guid? ClientId { get; set; }
	public Guid? ProjectId { get; set; }
	public Guid? PersonId { get; set; }
	public Guid? ActivityTypeId { get; set; }
	public Guid? ContractId { get; set; }

	/// <summary>Hours: Project, Person, Activity, ProjectPerson or PersonActivity. Profitability: Project or Client.</summary>
	public string? GroupBy { get; set; }
}

public sealed record ReportFiltersDto(
	IReadOnlyList<LookupItem> Clients,
	IReadOnlyList<LookupItem> Managers,
	IReadOnlyList<LookupItem> Projects,
	IReadOnlyList<LookupItem> ActivityTypes,
	IReadOnlyList<LookupItem> Contracts,
	string ReportingCurrency);

/// <summary>Summary for the reports home. Sections the user cannot see come null.</summary>
public sealed record ReportsOverviewDto(
	DateOnly Month,
	int? RagGreen,
	int? RagAmber,
	int? RagRed,
	int? RagWithoutReport,
	decimal? Hours,
	decimal? BillableHours,
	decimal? OccupancyPercent,
	decimal? Revenue,
	decimal? Margin,
	decimal? MarginPercent,
	string ReportingCurrency);

// ---------------------------------------------------------------- Hours, occupancy, overtime, contract consumption

public sealed record HoursRowDto(Guid? Id, string Label, Guid? SecondaryId, string? SecondaryLabel, decimal Hours, decimal BillableHours, decimal SharePercent);

public sealed record HoursReportDto(string GroupBy, IReadOnlyList<HoursRowDto> Rows, decimal TotalHours, decimal BillableHours);

/// <param name="CapacityHours">Expected hours: workday of the working days minus holidays and approved absences.</param>
/// <param name="Hours">Worked hours (logged).</param>
/// <param name="AbsenceHours">Hours of the workday covered by holidays and approved absences (not part of the capacity).</param>
public sealed record OccupancyRowDto(Guid PersonId, string PersonName, DateOnly Month, decimal CapacityHours, decimal Hours, decimal BillableHours, decimal? OccupancyPercent, decimal AbsenceHours = 0m);

public sealed record OccupancyReportDto(IReadOnlyList<DateOnly> Months, IReadOnlyList<OccupancyRowDto> Rows, decimal CapacityHours, decimal BillableHours, decimal? OccupancyPercent)
{
	/// <summary>Hours covered by holidays and approved absences.</summary>
	public decimal AbsenceHours => Rows.Sum(r => r.AbsenceHours);

	/// <summary>Worked hours (logged).</summary>
	public decimal Hours => Rows.Sum(r => r.Hours);
}

/// <summary>DayType: Working, HalfDay, NonWorking, Holiday, Absence or OutOfContract.</summary>
public sealed record OvertimeDayDto(DateOnly Date, string DayType, decimal ExpectedHours, decimal Hours, decimal OvertimeHours);

public sealed record OvertimeRowDto(Guid PersonId, string PersonName, decimal WorkingDayExcess, decimal NonWorkingDayHours, decimal TotalOvertime, IReadOnlyList<OvertimeDayDto> Days);

public sealed record OvertimeReportDto(IReadOnlyList<OvertimeRowDto> Rows, decimal TotalOvertime);

/// <summary>Status: Green, Amber or Red against the ContractConsumption thresholds (null without contracted hours).</summary>
public sealed record ContractConsumptionRowDto(
	Guid ContractId,
	string ContractName,
	string ClientName,
	string BillingMode,
	DateOnly Month,
	decimal? ContractedHours,
	decimal Hours,
	decimal? ConsumedPercent,
	decimal MonthElapsedPercent,
	decimal? DeviationPoints,
	string? Status,
	decimal? TotalHours,
	decimal AccumulatedHours);

public sealed record ContractConsumptionReportDto(DateOnly Month, IReadOnlyList<ContractConsumptionRowDto> Rows);

// ---------------------------------------------------------------- Costs and profitability

public sealed record CostRowDto(Guid PersonId, string PersonName, Guid ProjectId, string ProjectName, decimal Hours, decimal? AverageHourCost, decimal Cost, bool MissingCost);

public sealed record CostReportDto(
	string Currency,
	IReadOnlyList<CostRowDto> Rows,
	decimal Hours,
	decimal HourCost,
	decimal DirectOverhead,
	decimal GeneralOverhead,
	IReadOnlyList<string> PeopleWithoutCost,
	IReadOnlyList<string> MissingCurrencies);

public sealed record ProfitabilityMonthDto(
	DateOnly Month,
	decimal Hours,
	decimal Revenue,
	decimal HourCost,
	decimal DirectOverhead,
	decimal GeneralOverhead,
	decimal TotalCost,
	decimal Margin,
	decimal? MarginPercent);

public sealed record ProfitabilityRowDto(
	Guid Id,
	string Name,
	string? Secondary,
	decimal Hours,
	decimal Revenue,
	decimal HourCost,
	decimal DirectOverhead,
	decimal GeneralOverhead,
	decimal TotalCost,
	decimal Margin,
	decimal? MarginPercent,
	IReadOnlyList<ProfitabilityMonthDto> Months);

public sealed record ProfitabilityReportDto(
	string Currency,
	string GroupBy,
	IReadOnlyList<ProfitabilityRowDto> Rows,
	IReadOnlyList<ProfitabilityMonthDto> Months,
	ProfitabilityMonthDto Total,
	IReadOnlyList<string> PeopleWithoutCost,
	IReadOnlyList<string> MissingCurrencies);

// ---------------------------------------------------------------- Service report (client weekly sheet)

public sealed class ServiceReportQuery
{
	public Guid ContractId { get; set; }

	/// <summary>Any day of the month.</summary>
	[Query(Format = "yyyy-MM-dd")]
	public DateOnly Month { get; set; }
}

public sealed record ServiceWeekDto(DateOnly WeekStart, DateOnly From, DateOnly To, decimal Hours, decimal CumulativeHours, decimal? CumulativePercent, decimal? ExpectedCumulativeHours);

public sealed record ServiceRoleDto(string Role, decimal Hours, decimal SharePercent);

public sealed record ServicePersonDto(string Person, string Role, decimal Hours);

public sealed record ServiceProjectDto(string Code, string Name, decimal Hours);

public sealed record ServiceContactDto(string Name, string? Email, string? Role, bool ReceivesServiceReport);

public sealed class ServiceReportDto
{
	public Guid ContractId { get; set; }
	public string ClientName { get; set; } = string.Empty;
	public string ContractName { get; set; } = string.Empty;
	public string? ContractCode { get; set; }
	public string BillingMode { get; set; } = string.Empty;
	public DateOnly Month { get; set; }
	public string CompanyName { get; set; } = string.Empty;
	public decimal? ContractedHours { get; set; }
	public decimal Hours { get; set; }
	public decimal? ConsumedPercent { get; set; }
	public decimal? RemainingHours { get; set; }
	public decimal ProjectedHours { get; set; }
	public decimal? ProjectedPercent { get; set; }
	public decimal BusinessDays { get; set; }
	public decimal BusinessDaysElapsed { get; set; }
	public List<ServiceWeekDto> Weeks { get; set; } = [];
	public List<ServiceRoleDto> Roles { get; set; } = [];
	public List<ServicePersonDto> People { get; set; } = [];
	public List<ServiceProjectDto> Projects { get; set; } = [];
	public List<ServiceContactDto> Contacts { get; set; } = [];
}

public sealed record ServiceReportSendResultDto(int Recipients, IReadOnlyList<string> Emails);
