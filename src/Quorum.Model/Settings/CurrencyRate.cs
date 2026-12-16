using Quorum.Model.Common;

namespace Quorum.Model.Settings;

/// <summary>Exchange rate: 1 FromCurrency = Rate ToCurrency on the date.</summary>
public class CurrencyRate : AuditableEntity
{
	public DateOnly Date { get; set; }
	public string FromCurrency { get; set; } = string.Empty;
	public string ToCurrency { get; set; } = string.Empty;
	public decimal Rate { get; set; }
	public CurrencyRateSource Source { get; set; }
}
