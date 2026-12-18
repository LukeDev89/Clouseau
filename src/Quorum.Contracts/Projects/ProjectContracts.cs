using Quorum.Contracts.Common;

namespace Quorum.Contracts.Projects;

/// <summary>Project states (same names as the model enum).</summary>
public static class ProjectStatuses
{
	public const string Planned = "Planned";
	public const string Active = "Active";
	public const string OnHold = "OnHold";
	public const string Closed = "Closed";

	public static IReadOnlyList<string> All { get; } = [Planned, Active, OnHold, Closed];
}

public sealed class ProjectQuery : PageQuery
{
	/// <summary>Status name (null = all but closed when <see cref="IncludeClosed"/> is false).</summary>
	public string? Status { get; set; }
	public bool IncludeClosed { get; set; }
	public Guid? ClientId { get; set; }
	public Guid? ManagerPersonId { get; set; }
	public Guid? TeamId { get; set; }

	/// <summary>Only projects the current user manages.</summary>
	public bool Mine { get; set; }
}

public sealed record ProjectListItemDto(
	Guid Id,
	string Code,
	string Name,
	string Status,
	string? Color,
	Guid? ClientId,
	string? ClientName,
	Guid? ManagerPersonId,
	string? ManagerName,
	bool IsInternal,
	bool IsBillable,
	DateOnly StartDate,
	DateOnly? EndDate,
	decimal? BudgetHours,
	decimal LoadedHours,
	int AssignedPeople,
	string? LatestRag,
	DateOnly? LatestRagWeek);

public sealed class ProjectDto
{
	public Guid Id { get; set; }
	public string Code { get; set; } = string.Empty;
	public string Name { get; set; } = string.Empty;
	public string? Description { get; set; }
	public Guid? ClientId { get; set; }
	public string? ClientName { get; set; }
	public Guid? TeamId { get; set; }
	public string? TeamName { get; set; }
	public Guid? ContractId { get; set; }
	public string? ContractName { get; set; }
	public string? ContractBillingMode { get; set; }
	public Guid? ManagerPersonId { get; set; }
	public string? ManagerName { get; set; }
	public DateOnly StartDate { get; set; }
	public DateOnly? EndDate { get; set; }
	public string Status { get; set; } = ProjectStatuses.Planned;
	public bool IsInternal { get; set; }
	public bool IsBillable { get; set; }
	public decimal? BudgetHours { get; set; }
	public decimal? BudgetAmount { get; set; }
	public string Currency { get; set; } = "ARS";
	public string? Color { get; set; }
	public string? LatestRag { get; set; }
	public DateOnly? LatestRagWeek { get; set; }
	public bool CanEdit { get; set; }
	public bool CanAssign { get; set; }
}

public sealed class SaveProjectRequest
{
	public string Code { get; set; } = string.Empty;
	public string Name { get; set; } = string.Empty;
	public string? Description { get; set; }
	public Guid? ClientId { get; set; }
	public Guid? ContractId { get; set; }
	/// <summary>Team the project belongs to (one of the user's teams).</summary>
	public Guid? TeamId { get; set; }
	public Guid? ManagerPersonId { get; set; }
	public DateOnly StartDate { get; set; }
	public DateOnly? EndDate { get; set; }
	public string Status { get; set; } = ProjectStatuses.Planned;
	public bool IsInternal { get; set; }
	public bool IsBillable { get; set; } = true;
	public decimal? BudgetHours { get; set; }
	public decimal? BudgetAmount { get; set; }
	public string Currency { get; set; } = "ARS";
	public string? Color { get; set; }
}

public sealed record AssignmentDto(
	Guid Id,
	Guid PersonId,
	string PersonName,
	Guid? JobRoleId,
	string? JobRoleName,
	DateOnly From,
	DateOnly? To,
	decimal SoldAllocationPercent,
	decimal PlannedAllocationPercent,
	decimal? BillRateOverride,
	bool IsCurrent,
	decimal LoadedHours);

public sealed class SaveAssignmentRequest
{
	public Guid PersonId { get; set; }
	public Guid? JobRoleId { get; set; }
	public DateOnly From { get; set; }
	public DateOnly? To { get; set; }
	public decimal SoldAllocationPercent { get; set; } = 100;
	public decimal PlannedAllocationPercent { get; set; } = 100;
	public decimal? BillRateOverride { get; set; }
}

public sealed record HoursByMonthDto(int Year, int Month, decimal Hours, decimal BillableHours);

public sealed record HoursByPersonDto(Guid PersonId, string PersonName, decimal Hours, decimal BillableHours);

/// <summary>Hours loaded (TimeEntry) against the budget.</summary>
public sealed class ProjectHoursSummaryDto
{
	public decimal? BudgetHours { get; set; }
	public decimal LoadedHours { get; set; }
	public decimal BillableHours { get; set; }

	/// <summary>Loaded / budget in percent (null without budget).</summary>
	public decimal? ConsumedPercent { get; set; }
	public decimal? RemainingHours { get; set; }
	public DateOnly? FirstEntry { get; set; }
	public DateOnly? LastEntry { get; set; }
	public List<HoursByMonthDto> ByMonth { get; set; } = [];
	public List<HoursByPersonDto> ByPerson { get; set; } = [];
}

public sealed record OccupancyProjectDto(Guid ProjectId, string Code, string Name, decimal PlannedPercent, decimal PlannedHours, decimal LoadedHours);

public sealed record OccupancyPersonDto(
	Guid PersonId,
	string PersonName,
	string? JobRoleName,
	decimal CapacityHours,
	decimal PlannedHours,
	decimal? PlannedPercent,
	decimal LoadedHours,
	decimal? LoadedPercent,
	bool IsOverallocated,
	IReadOnlyList<OccupancyProjectDto> Projects);

/// <summary>Team occupancy for a month: capacity (working calendar) vs planned allocation vs loaded hours.</summary>
public sealed record TeamOccupancyDto(int Year, int Month, IReadOnlyList<OccupancyPersonDto> People);
