using Quorum.Model.Sistema;

namespace Quorum.Services.Comun;

/// <summary>
/// Conversión de moneda con <see cref="CurrencyRate"/> del día o, si no hay, la última anterior. Misma moneda: 1. Si solo existe la cotización
/// inversa se usa 1/tasa. Entre dos monedas extranjeras se cruza por ARS (USD-&gt;ARS y EUR-&gt;ARS dan USD-&gt;EUR).
/// </summary>
public interface IConversorMoneda
{
	/// <summary>Null si no hay cotización (ni directa, ni inversa, ni cruzada por ARS) en la fecha o antes.</summary>
	Task<decimal?> ObtenerTasaAsync(string desde, string hacia, DateOnly fecha, CancellationToken cancellationToken = default);

	Task<decimal?> ConvertirAsync(decimal monto, string desde, string hacia, DateOnly fecha, CancellationToken cancellationToken = default);
}

/// <summary>Cálculo puro sobre una lista de cotizaciones (para unitarios y para reportes que ya las cargaron).</summary>
public static class ConversionMoneda
{
	public const string MonedaPivote = Currencies.Ars;

	public static decimal? Tasa(IReadOnlyCollection<CurrencyRate> cotizaciones, string desde, string hacia, DateOnly fecha)
	{
		desde = desde.Trim().ToUpperInvariant();
		hacia = hacia.Trim().ToUpperInvariant();
		if (desde == hacia)
			return 1m;

		if (Directa(cotizaciones, desde, hacia, fecha) is { } directa)
			return directa;
		if (Directa(cotizaciones, hacia, desde, fecha) is { } inversa && inversa != 0)
			return Math.Round(1m / inversa, 10);

		if (desde != MonedaPivote && hacia != MonedaPivote
			&& Tasa(cotizaciones, desde, MonedaPivote, fecha) is { } aPivote
			&& Tasa(cotizaciones, hacia, MonedaPivote, fecha) is { } desdePivote && desdePivote != 0)
			return Math.Round(aPivote / desdePivote, 10);

		return null;
	}

	public static decimal? Convertir(IReadOnlyCollection<CurrencyRate> cotizaciones, decimal monto, string desde, string hacia, DateOnly fecha) =>
		Tasa(cotizaciones, desde, hacia, fecha) is { } tasa ? Math.Round(monto * tasa, 2, MidpointRounding.AwayFromZero) : null;

	private static decimal? Directa(IEnumerable<CurrencyRate> cotizaciones, string origen, string destino, DateOnly fecha) =>
		cotizaciones
			.Where(c => c.FromCurrency == origen && c.ToCurrency == destino && c.Date <= fecha)
			.OrderByDescending(c => c.Date)
			.Select(c => (decimal?)c.Rate)
			.FirstOrDefault();
}

public sealed class ConversorMoneda(QuorumDbContext db) : IConversorMoneda
{
	public async Task<decimal?> ObtenerTasaAsync(string desde, string hacia, DateOnly fecha, CancellationToken cancellationToken = default)
	{
		desde = desde.Trim().ToUpperInvariant();
		hacia = hacia.Trim().ToUpperInvariant();
		if (desde == hacia)
			return 1m;
		var monedas = new[] { desde, hacia, ConversionMoneda.MonedaPivote };
		// Solo la última cotización de cada par en la fecha o antes: es lo único que usa el cálculo.
		var cotizaciones = await db.Set<CurrencyRate>().AsNoTracking()
			.Where(c => c.Date <= fecha && monedas.Contains(c.FromCurrency) && monedas.Contains(c.ToCurrency))
			.GroupBy(c => new { c.FromCurrency, c.ToCurrency })
			.Select(g => g.OrderByDescending(c => c.Date).First())
			.ToListAsync(cancellationToken);
		return ConversionMoneda.Tasa(cotizaciones, desde, hacia, fecha);
	}

	public async Task<decimal?> ConvertirAsync(decimal monto, string desde, string hacia, DateOnly fecha, CancellationToken cancellationToken = default) =>
		await ObtenerTasaAsync(desde, hacia, fecha, cancellationToken) is { } tasa ? Math.Round(monto * tasa, 2, MidpointRounding.AwayFromZero) : null;
}
