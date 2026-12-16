using System.Globalization;
using System.Net.Http.Json;
using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Quorum.Contracts.Common;
using Quorum.Contracts.Settings;
using Quorum.Model.Settings;
using Quorum.Services.Security;
using Quorum.Contracts.Errors;
using Quorum.Services.Common;

namespace Quorum.Services.Settings;

/// <summary>
/// Settings of the automatic exchange rate update (section <c>ExchangeRate</c>, same as Tecton): provider compatible with
/// DolarApi at <c>ProviderUrl</c>, every <c>IntervalHours</c>, currencies in <c>Currencies</c> (USD by default) and dollar type <c>DollarType</c>
/// (oficial). <c>Enabled=false</c> turns it off.
/// </summary>
public sealed record ExchangeRateSettings(bool Enabled, Uri ProviderUrl, TimeSpan Interval, string DollarType, IReadOnlyList<string> Currencies)
{
	public const string DefaultProviderUrl = "https://dolarapi.com/";

	public static ExchangeRateSettings From(IConfiguration? configuration)
	{
		var section = configuration?.GetSection("ExchangeRate");
		var enabled = !bool.TryParse(section?["Enabled"], out var e) || e;
		var url = section?["ProviderUrl"];
		if (string.IsNullOrWhiteSpace(url))
			url = DefaultProviderUrl;
		if (!Uri.TryCreate(url.EndsWith('/') ? url : url + "/", UriKind.Absolute, out var providerUrl) || providerUrl.Scheme is not ("http" or "https"))
			throw new InvalidOperationException($"ExchangeRate:ProviderUrl is not a valid http(s) URL: '{url}'.");
		var hours = double.TryParse(section?["IntervalHours"], NumberStyles.Float, CultureInfo.InvariantCulture, out var h) && h > 0 ? h : 4;
		var dollarType = section?["DollarType"];
		var currencies = section?.GetSection("Currencies").Get<string[]>() is { Length: > 0 } list
			? list.Select(c => c.Trim().ToUpperInvariant()).Where(Model.Common.Currencies.IsValid).Distinct().ToArray()
			: [Model.Common.Currencies.Usd];
		return new ExchangeRateSettings(enabled, providerUrl, TimeSpan.FromHours(hours),
			string.IsNullOrWhiteSpace(dollarType) ? "oficial" : dollarType.Trim().ToLowerInvariant(), currencies);
	}
}

/// <summary>Rate of a foreign currency in pesos (CODE -&gt; ARS). Null if it could not be fetched (no exception).</summary>
public interface IExchangeRateProvider
{
	Task<decimal?> GetRateToArsAsync(string currencyCode, CancellationToken cancellationToken = default);
}

/// <summary>
/// DolarApi.com (the same source as Bassline and Tecton): USD with the configured type (oficial, sell value); the rest through
/// <c>v1/cotizaciones/{code}</c>.
/// </summary>
public sealed class DolarApiExchangeRateProvider(HttpClient http, IConfiguration configuration, ILogger<DolarApiExchangeRateProvider> logger) : IExchangeRateProvider
{
	private readonly string _dollarType = ExchangeRateSettings.From(configuration).DollarType;

	public async Task<decimal?> GetRateToArsAsync(string currencyCode, CancellationToken cancellationToken = default)
	{
		if (string.IsNullOrWhiteSpace(currencyCode))
			return null;
		var code = currencyCode.Trim().ToUpperInvariant();
		var path = code == "USD" ? $"v1/dolares/{_dollarType}" : $"v1/cotizaciones/{code.ToLowerInvariant()}";
		try
		{
			var quote = await http.GetFromJsonAsync<DolarQuote>(path, cancellationToken);
			if (quote is null)
				return null;
			var value = quote.Sell > 0 ? quote.Sell : quote.Buy;
			return value > 0 ? value : null;
		}
		catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException or NotSupportedException)
		{
			logger.LogWarning(ex, "Could not get the {Code} rate from DolarApi", code);
			return null;
		}
	}

	private sealed record DolarQuote(decimal Buy, decimal Sell);
}

/// <summary>Configuration &gt; Exchange rates: query, manual entry and update from the provider.</summary>
public interface ICurrencyRateService
{
	Task<PagedResult<CurrencyRateDto>> ListAsync(CurrencyRateQuery query, CancellationToken cancellationToken = default);
	Task<CurrencyRateDto> SaveManualAsync(SaveCurrencyRateRequest request, CancellationToken cancellationToken = default);
	Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);

	/// <summary>Fetches today's rate of the configured currencies from the provider. Does not throw: returns how many it updated and the error, if any.</summary>
	Task<CurrencyUpdateResult> UpdateFromProviderAsync(CancellationToken cancellationToken = default);
}

public sealed class SaveCurrencyRateRequestValidator : AbstractValidator<SaveCurrencyRateRequest>
{
	public SaveCurrencyRateRequestValidator()
	{
		RuleFor(x => x.FromCurrency).Must(Currencies.IsValid).WithError(ErrorCodes.Input.InvalidCurrency);
		RuleFor(x => x.ToCurrency).Must(Currencies.IsValid).WithError(ErrorCodes.Input.InvalidCurrency);
		RuleFor(x => x.ToCurrency).NotEqual(x => x.FromCurrency).WithError(ErrorCodes.Input.SameCurrencies);
		RuleFor(x => x.Rate).GreaterThan(0);
		RuleFor(x => x.Date).NotEqual(default(DateOnly));
	}
}

public sealed class CurrencyRateService(
	QuorumDbContext db,
	IExchangeRateProvider provider,
	IConfiguration configuration,
	IAuditLogger audit,
	TimeProvider clock,
	ILogger<CurrencyRateService> logger) : ICurrencyRateService
{
	public async Task<PagedResult<CurrencyRateDto>> ListAsync(CurrencyRateQuery query, CancellationToken cancellationToken = default)
	{
		var rates = db.Set<CurrencyRate>().AsNoTracking();
		if (!string.IsNullOrWhiteSpace(query.FromCurrency))
			rates = rates.Where(r => r.FromCurrency == query.FromCurrency.ToUpper());
		if (query.From is { } from)
			rates = rates.Where(r => r.Date >= from);
		if (query.To is { } to)
			rates = rates.Where(r => r.Date <= to);
		return await rates
			.OrderByDescending(r => r.Date).ThenBy(r => r.FromCurrency)
			.Select(r => new CurrencyRateDto(r.Id, r.Date, r.FromCurrency, r.ToCurrency, r.Rate, r.Source.ToString()))
			.ToPagedResultAsync(query, cancellationToken);
	}

	public async Task<CurrencyRateDto> SaveManualAsync(SaveCurrencyRateRequest request, CancellationToken cancellationToken = default)
	{
		var rate = await UpsertAsync(request.Date, request.FromCurrency.ToUpperInvariant(), request.ToCurrency.ToUpperInvariant(), request.Rate, CurrencyRateSource.Manual, cancellationToken);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(AuditActions.ExchangeRateLoaded, nameof(CurrencyRate), rate.Id.ToString(), request, cancellationToken);
		return new CurrencyRateDto(rate.Id, rate.Date, rate.FromCurrency, rate.ToCurrency, rate.Rate, rate.Source.ToString());
	}

	public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
	{
		var rate = await db.Set<CurrencyRate>().FirstOrDefaultAsync(r => r.Id == id, cancellationToken) ?? throw new NotFoundException();
		db.Set<CurrencyRate>().Remove(rate);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(AuditActions.ExchangeRateDeleted, nameof(CurrencyRate), id.ToString(), new { rate.Date, rate.FromCurrency, rate.ToCurrency, rate.Rate }, cancellationToken);
	}

	public async Task<CurrencyUpdateResult> UpdateFromProviderAsync(CancellationToken cancellationToken = default)
	{
		var settings = ExchangeRateSettings.From(configuration);
		var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
		var updated = 0;
		var errors = new List<string>();
		foreach (var code in settings.Currencies.Where(c => c != Currencies.Ars))
		{
			var value = await provider.GetRateToArsAsync(code, cancellationToken);
			if (value is not { } rate || rate <= 0)
			{
				errors.Add(ErrorTexts.Format(ErrorCodes.ExchangeRates.ProviderRateMissing, code));
				continue;
			}
			var existing = await db.Set<CurrencyRate>().FirstOrDefaultAsync(r => r.Date == today && r.FromCurrency == code && r.ToCurrency == Currencies.Ars, cancellationToken);
			// A manual entry for the day takes precedence over the automatic one.
			if (existing is { Source: CurrencyRateSource.Manual })
				continue;
			await UpsertAsync(today, code, Currencies.Ars, rate, CurrencyRateSource.DolarApi, cancellationToken);
			updated++;
		}
		await db.SaveChangesAsync(cancellationToken);
		if (errors.Count > 0)
			logger.LogWarning("Exchange rate update with missing rates: {Errors}", string.Join(" ", errors));
		return new CurrencyUpdateResult(updated, errors.Count == 0 ? null : string.Join(" ", errors));
	}

	private async Task<CurrencyRate> UpsertAsync(DateOnly date, string from, string to, decimal value, CurrencyRateSource source, CancellationToken cancellationToken)
	{
		var rate = await db.Set<CurrencyRate>().FirstOrDefaultAsync(r => r.Date == date && r.FromCurrency == from && r.ToCurrency == to, cancellationToken);
		if (rate is null)
		{
			rate = new CurrencyRate { Date = date, FromCurrency = from, ToCurrency = to };
			db.Set<CurrencyRate>().Add(rate);
		}
		rate.Rate = value;
		rate.Source = source;
		return rate;
	}
}
