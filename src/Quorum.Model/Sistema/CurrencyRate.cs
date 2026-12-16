using Quorum.Model.Comun;

namespace Quorum.Model.Sistema;

/// <summary>Cotización: 1 FromCurrency = Rate ToCurrency en la fecha.</summary>
public class CurrencyRate : AuditableEntity
{
	public DateOnly Date { get; set; }
	public string FromCurrency { get; set; } = string.Empty;
	public string ToCurrency { get; set; } = string.Empty;
	public decimal Rate { get; set; }
	public CurrencyRateSource Source { get; set; }
}
