using System.Text.Json.Serialization;
using Quorum.Contracts.Comun;

namespace Quorum.Contracts.Inventario;

[JsonConverter(typeof(JsonStringEnumConverter<AssetKind>))]
public enum AssetKind
{
	Laptop,
	Monitor,
	Phone,
	Peripheral,
	Other,
}

[JsonConverter(typeof(JsonStringEnumConverter<AssetState>))]
public enum AssetState
{
	Available,
	Assigned,
	Repair,
	Lost,
	Retired,
}

[JsonConverter(typeof(JsonStringEnumConverter<SubscriptionBillingPeriod>))]
public enum SubscriptionBillingPeriod
{
	Monthly,
	Annual,
	OneTime,
}

[JsonConverter(typeof(JsonStringEnumConverter<AssetEventType>))]
public enum AssetEventType
{
	Created,
	Updated,
	Assigned,
	Returned,
	StatusChanged,
	Note,
}

/// <summary>Inventory rules shared by the API and the web.</summary>
public static class InventoryRules
{
	/// <summary>A renewal within this many days (or overdue) is flagged.</summary>
	public const int RenewalWarningDays = 30;
	public const int DefaultUsefulLifeMonths = 36;
}

public sealed class AssetQuery : PageQuery
{
	public AssetKind? Type { get; set; }
	public AssetState? Status { get; set; }
	public Guid? PersonId { get; set; }
}

public sealed record AssetListItemDto(
	Guid Id,
	string Code,
	AssetKind Type,
	string? Brand,
	string? Model,
	string? SerialNumber,
	AssetState Status,
	Guid? AssignedPersonId,
	string? AssignedPersonName,
	DateOnly? AssignedFrom,
	DateOnly? PurchaseDate,
	decimal? PurchaseCost,
	string Currency);

public sealed record AssetAssignmentDto(Guid Id, Guid PersonId, string PersonName, DateOnly From, DateOnly? To, string? Notes);

public sealed record AssetEventDto(Guid Id, DateTimeOffset At, AssetEventType Type, string? PersonName, AssetState? Status, string? Notes, string? UserName);

public sealed record AssetDto(
	Guid Id,
	string Code,
	AssetKind Type,
	string? Brand,
	string? Model,
	string? SerialNumber,
	string? Specs,
	DateOnly? PurchaseDate,
	decimal? PurchaseCost,
	string Currency,
	int UsefulLifeMonths,
	AssetState Status,
	string? Notes,
	Guid? AssignedPersonId,
	string? AssignedPersonName,
	DateOnly? AssignedFrom,
	decimal? MonthlyDepreciation,
	decimal? BookValue,
	IReadOnlyList<AssetAssignmentDto> Assignments,
	IReadOnlyList<AssetEventDto> Timeline);

public sealed class SaveAssetRequest
{
	public string Code { get; set; } = string.Empty;
	public AssetKind Type { get; set; } = AssetKind.Laptop;
	public string? Brand { get; set; }
	public string? Model { get; set; }
	public string? SerialNumber { get; set; }
	public string? Specs { get; set; }
	public DateOnly? PurchaseDate { get; set; }
	public decimal? PurchaseCost { get; set; }
	public string Currency { get; set; } = "ARS";
	public int UsefulLifeMonths { get; set; } = InventoryRules.DefaultUsefulLifeMonths;
	public string? Notes { get; set; }
}

public sealed class AssignAssetRequest
{
	public Guid PersonId { get; set; }
	public DateOnly From { get; set; }
	public string? Notes { get; set; }
}

public sealed class ReturnAssetRequest
{
	public DateOnly Date { get; set; }
	/// <summary>Status after the return (Available, Repair, Lost or Retired).</summary>
	public AssetState Status { get; set; } = AssetState.Available;
	public string? Notes { get; set; }
}

public sealed class ChangeAssetStatusRequest
{
	public AssetState Status { get; set; }
	public string? Notes { get; set; }
}

public sealed class AddAssetNoteRequest
{
	public string Notes { get; set; } = string.Empty;
}

public sealed class SubscriptionQuery : PageQuery
{
	/// <summary>Only active subscriptions whose renewal is within <see cref="InventoryRules.RenewalWarningDays"/> days (or overdue).</summary>
	public bool? RenewalSoon { get; set; }
	public bool IncludeEnded { get; set; }
	public Guid? PersonId { get; set; }
}

public sealed record SubscriptionListItemDto(
	Guid Id,
	string Name,
	string? Vendor,
	int Seats,
	int UsedSeats,
	decimal Cost,
	string Currency,
	SubscriptionBillingPeriod BillingPeriod,
	decimal MonthlyCost,
	DateOnly StartDate,
	DateOnly? EndDate,
	DateOnly? RenewalDate,
	int? DaysToRenewal,
	bool RenewalSoon,
	bool IsActive);

public sealed record SubscriptionSeatDto(Guid Id, Guid PersonId, string PersonName, DateOnly From, DateOnly? To);

public sealed record SubscriptionDto(
	Guid Id,
	string Name,
	string? Vendor,
	int Seats,
	int UsedSeats,
	decimal Cost,
	string Currency,
	SubscriptionBillingPeriod BillingPeriod,
	decimal MonthlyCost,
	DateOnly StartDate,
	DateOnly? EndDate,
	DateOnly? RenewalDate,
	int? DaysToRenewal,
	bool RenewalSoon,
	bool IsActive,
	string? Notes,
	IReadOnlyList<SubscriptionSeatDto> SeatAssignments);

public sealed class SaveSubscriptionRequest
{
	public string Name { get; set; } = string.Empty;
	public string? Vendor { get; set; }
	public int Seats { get; set; } = 1;
	/// <summary>Total amount of one billing period for all seats.</summary>
	public decimal Cost { get; set; }
	public string Currency { get; set; } = "ARS";
	public SubscriptionBillingPeriod BillingPeriod { get; set; } = SubscriptionBillingPeriod.Monthly;
	public DateOnly StartDate { get; set; }
	public DateOnly? EndDate { get; set; }
	public DateOnly? RenewalDate { get; set; }
	public string? Notes { get; set; }
}

public sealed class AssignSeatRequest
{
	public Guid PersonId { get; set; }
	public DateOnly From { get; set; }
}

public sealed class ReleaseSeatRequest
{
	public DateOnly To { get; set; }
}

/// <summary>Inventory cost of a month in one currency: subscriptions plus straight-line depreciation of assets.</summary>
public sealed record InventoryMonthlyCostDto(DateOnly Month, string Currency, decimal SubscriptionCost, decimal AssetDepreciation)
{
	public decimal Total => SubscriptionCost + AssetDepreciation;
}

public sealed record InventorySummaryDto(
	int Assets,
	int Assigned,
	int Available,
	int InRepair,
	int ActiveSubscriptions,
	int SeatsUsed,
	int SeatsTotal,
	int RenewalsSoon,
	IReadOnlyList<InventoryMonthlyCostDto> CurrentMonthCost);

public sealed record MyAssetDto(Guid Id, string Code, AssetKind Type, string? Brand, string? Model, string? SerialNumber, string? Specs, DateOnly From);

public sealed record MySubscriptionDto(Guid Id, string Name, string? Vendor, DateOnly From, DateOnly? RenewalDate);

public sealed record MyEquipmentDto(Guid? PersonId, string? PersonName, IReadOnlyList<MyAssetDto> Assets, IReadOnlyList<MySubscriptionDto> Subscriptions);
