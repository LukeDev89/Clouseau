using Quorum.Model.Common;

namespace Quorum.Model.Clients;

/// <summary>Contract with un client.</summary>
public class Contract : AuditableEntity
{
	public Guid ClientId { get; set; }
	public Client Client { get; set; } = null!;
	public string Name { get; set; } = string.Empty;
	public string? Code { get; set; }
	public DateOnly StartDate { get; set; }
	public DateOnly? EndDate { get; set; }
	public BillingMode BillingMode { get; set; }
	public string Currency { get; set; } = Currencies.Ars;
	public decimal? MonthlyHours { get; set; }
	public decimal? TotalHours { get; set; }
	public decimal? FixedAmount { get; set; }
	public decimal? MonthlyFee { get; set; }
	public bool IsActive { get; set; } = true;
	public List<ContractRate> Rates { get; set; } = [];
}
