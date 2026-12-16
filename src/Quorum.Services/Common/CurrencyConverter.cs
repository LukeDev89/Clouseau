using Quorum.Model.Settings;

namespace Quorum.Services.Common;

/// <summary>
/// Currency conversion with the <see cref="CurrencyRate"/> of the day or, if there is none, the latest previous one. Same currency: 1. If only
/// the inverse rate exists, 1/rate is used. Between two foreign currencies it crosses through ARS (USD-&gt;ARS and EUR-&gt;ARS give USD-&gt;EUR).
/// </summary>
public interface ICurrencyConverter
{
	/// <summary>Null if there is no rate (direct, inverse or crossed through ARS) on or before the date.</summary>
	Task<decimal?> GetRateAsync(string from, string to, DateOnly date, CancellationToken cancellationToken = default);

	Task<decimal?> ConvertAsync(decimal amount, string from, string to, DateOnly date, CancellationToken cancellationToken = default);
}

/// <summary>Pure calculation over a list of exchange rates (for unit tests and for reports that already loaded them).</summary>
public static class CurrencyConversion
{
	public const string PivotCurrency = Currencies.Ars;

	public static decimal? Rate(IReadOnlyCollection<CurrencyRate> exchangeRates, string from, string to, DateOnly date)
	{
		from = from.Trim().ToUpperInvariant();
		to = to.Trim().ToUpperInvariant();
		if (from == to)
			return 1m;

		if (Direct(exchangeRates, from, to, date) is { } direct)
			return direct;
		if (Direct(exchangeRates, to, from, date) is { } inverse && inverse != 0)
			return Math.Round(1m / inverse, 10);

		if (from != PivotCurrency && to != PivotCurrency
			&& Rate(exchangeRates, from, PivotCurrency, date) is { } toPivot
			&& Rate(exchangeRates, to, PivotCurrency, date) is { } fromPivot && fromPivot != 0)
			return Math.Round(toPivot / fromPivot, 10);

		return null;
	}

	public static decimal? Convert(IReadOnlyCollection<CurrencyRate> exchangeRates, decimal amount, string from, string to, DateOnly date) =>
		Rate(exchangeRates, from, to, date) is { } rate ? Math.Round(amount * rate, 2, MidpointRounding.AwayFromZero) : null;

	private static decimal? Direct(IEnumerable<CurrencyRate> exchangeRates, string source, string target, DateOnly date) =>
		exchangeRates
			.Where(c => c.FromCurrency == source && c.ToCurrency == target && c.Date <= date)
			.OrderByDescending(c => c.Date)
			.Select(c => (decimal?)c.Rate)
			.FirstOrDefault();
}

public sealed class CurrencyConverter(QuorumDbContext db) : ICurrencyConverter
{
	public async Task<decimal?> GetRateAsync(string from, string to, DateOnly date, CancellationToken cancellationToken = default)
	{
		from = from.Trim().ToUpperInvariant();
		to = to.Trim().ToUpperInvariant();
		if (from == to)
			return 1m;
		var currencies = new[] { from, to, CurrencyConversion.PivotCurrency };
		// Only the latest rate of each pair on or before the date: that is all the calculation uses.
		var exchangeRates = await db.Set<CurrencyRate>().AsNoTracking()
			.Where(c => c.Date <= date && currencies.Contains(c.FromCurrency) && currencies.Contains(c.ToCurrency))
			.GroupBy(c => new { c.FromCurrency, c.ToCurrency })
			.Select(g => g.OrderByDescending(c => c.Date).First())
			.ToListAsync(cancellationToken);
		return CurrencyConversion.Rate(exchangeRates, from, to, date);
	}

	public async Task<decimal?> ConvertAsync(decimal amount, string from, string to, DateOnly date, CancellationToken cancellationToken = default) =>
		await GetRateAsync(from, to, date, cancellationToken) is { } rate ? Math.Round(amount * rate, 2, MidpointRounding.AwayFromZero) : null;
}
