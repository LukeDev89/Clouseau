using Quorum.Contracts.Comun;

namespace Quorum.Contracts.Clientes;

/// <summary>Billing modes (same names as the model enum).</summary>
public static class BillingModes
{
	public const string TimeAndMaterials = "TimeAndMaterials";
	public const string FixedPrice = "FixedPrice";
	public const string Retainer = "Retainer";

	public static IReadOnlyList<string> All { get; } = [TimeAndMaterials, FixedPrice, Retainer];
}

public sealed class ClientQuery : PageQuery
{
	/// <summary>null = all, true = active only, false = inactive only.</summary>
	public bool? Active { get; set; } = true;
}

public sealed record ClientListItemDto(Guid Id, string Name, string? TaxId, string? Industry, bool IsActive, int Contacts, int ActiveContracts, int Projects);

public sealed record ClientContactDto(Guid Id, string Name, string? Email, string? Phone, string? Role, bool ReceivesServiceReport);

public sealed record ContractListItemDto(
	Guid Id,
	string Name,
	string? Code,
	string BillingMode,
	string Currency,
	DateOnly StartDate,
	DateOnly? EndDate,
	decimal? MonthlyHours,
	decimal? TotalHours,
	decimal? FixedAmount,
	decimal? MonthlyFee,
	bool IsActive,
	int Rates,
	int Projects);

public sealed class ClientDto
{
	public Guid Id { get; set; }
	public string Name { get; set; } = string.Empty;
	public string? TaxId { get; set; }
	public string? Industry { get; set; }
	public bool IsActive { get; set; }
	public string? Notes { get; set; }
	public List<ClientContactDto> Contacts { get; set; } = [];
	public List<ContractListItemDto> Contracts { get; set; } = [];
}

public sealed class SaveClientRequest
{
	public string Name { get; set; } = string.Empty;
	public string? TaxId { get; set; }
	public string? Industry { get; set; }
	public bool IsActive { get; set; } = true;
	public string? Notes { get; set; }
}

public sealed class SaveContactRequest
{
	public string Name { get; set; } = string.Empty;
	public string? Email { get; set; }
	public string? Phone { get; set; }
	public string? Role { get; set; }
	public bool ReceivesServiceReport { get; set; }
}

public sealed record ContractRateDto(Guid Id, Guid? JobRoleId, string? JobRoleName, Guid? SeniorityId, string? SeniorityName, decimal HourlyRate);

public sealed class ContractDto
{
	public Guid Id { get; set; }
	public Guid ClientId { get; set; }
	public string ClientName { get; set; } = string.Empty;
	public string Name { get; set; } = string.Empty;
	public string? Code { get; set; }
	public DateOnly StartDate { get; set; }
	public DateOnly? EndDate { get; set; }
	public string BillingMode { get; set; } = BillingModes.TimeAndMaterials;
	public string Currency { get; set; } = "ARS";
	public decimal? MonthlyHours { get; set; }
	public decimal? TotalHours { get; set; }
	public decimal? FixedAmount { get; set; }
	public decimal? MonthlyFee { get; set; }
	public bool IsActive { get; set; }
	public List<ContractRateDto> Rates { get; set; } = [];
}

public sealed class SaveContractRequest
{
	public string Name { get; set; } = string.Empty;
	public string? Code { get; set; }
	public DateOnly StartDate { get; set; }
	public DateOnly? EndDate { get; set; }
	public string BillingMode { get; set; } = BillingModes.TimeAndMaterials;
	public string Currency { get; set; } = "ARS";
	public decimal? MonthlyHours { get; set; }
	public decimal? TotalHours { get; set; }
	public decimal? FixedAmount { get; set; }
	public decimal? MonthlyFee { get; set; }
	public bool IsActive { get; set; } = true;
}

public sealed class SaveContractRateRequest
{
	public Guid? JobRoleId { get; set; }
	public Guid? SeniorityId { get; set; }
	public decimal HourlyRate { get; set; }
}
