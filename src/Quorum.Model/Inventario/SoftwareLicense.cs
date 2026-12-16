using Quorum.Model.Comun;

namespace Quorum.Model.Inventario;

/// <summary>Licencia de software de la empresa.</summary>
public class SoftwareLicense : AuditableEntity
{
	public string Name { get; set; } = string.Empty;
	public string? Vendor { get; set; }
	public int Seats { get; set; }
	public decimal Cost { get; set; }
	public string Currency { get; set; } = Currencies.Ars;
	public BillingPeriod BillingPeriod { get; set; }
	public DateOnly? RenewalDate { get; set; }
	public string? Notes { get; set; }
	public List<SoftwareLicenseAssignment> Assignments { get; set; } = [];
}
