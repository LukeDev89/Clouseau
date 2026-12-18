using Quorum.Model.Settings;
using Quorum.Services.Common;

namespace Quorum.UnitTests.Common;

public class CurrencyConversionTests
{
	private static readonly DateOnly Day1 = new(2026, 7, 1);
	private static readonly DateOnly Day5 = new(2026, 7, 5);

	private static readonly CurrencyRate[] ExchangeRates =
	[
		new() { Date = Day1, FromCurrency = "USD", ToCurrency = "ARS", Rate = 1000m },
		new() { Date = Day5, FromCurrency = "USD", ToCurrency = "ARS", Rate = 1100m },
		new() { Date = Day1, FromCurrency = "EUR", ToCurrency = "ARS", Rate = 1200m },
	];

	[Fact]
	public void Same_currency_has_rate_one()
	{
		Assert.Equal(1m, CurrencyConversion.Rate([], "ARS", "ars", Day1));
	}

	[Fact]
	public void Uses_the_direct_quote_of_the_day_or_the_latest_before()
	{
		Assert.Equal(1000m, CurrencyConversion.Rate(ExchangeRates, "USD", "ARS", Day1));
		Assert.Equal(1000m, CurrencyConversion.Rate(ExchangeRates, "USD", "ARS", Day1.AddDays(3)));
		Assert.Equal(1100m, CurrencyConversion.Rate(ExchangeRates, "USD", "ARS", Day5.AddDays(30)));
	}

	[Fact]
	public void Without_previous_quote_there_is_no_rate()
	{
		Assert.Null(CurrencyConversion.Rate(ExchangeRates, "USD", "ARS", Day1.AddDays(-1)));
		Assert.Null(CurrencyConversion.Convert(ExchangeRates, 10m, "USD", "ARS", Day1.AddDays(-1)));
	}

	[Fact]
	public void Inverse_rate_comes_from_the_direct_one()
	{
		Assert.Equal(0.001m, CurrencyConversion.Rate(ExchangeRates, "ARS", "USD", Day1));
		Assert.Equal(10m, CurrencyConversion.Convert(ExchangeRates, 10_000m, "ARS", "USD", Day1));
	}

	[Fact]
	public void Between_two_foreign_currencies_crosses_through_pesos()
	{
		Assert.Equal(1.2m, CurrencyConversion.Rate(ExchangeRates, "EUR", "USD", Day1));
		Assert.Equal(120m, CurrencyConversion.Convert(ExchangeRates, 100m, "EUR", "USD", Day1));
	}

	[Fact]
	public void Convert_rounds_to_two_decimals()
	{
		Assert.Equal(12345.52m, CurrencyConversion.Convert([new CurrencyRate { Date = Day1, FromCurrency = "USD", ToCurrency = "ARS", Rate = 1000.123456m }], 12.344m, "USD", "ARS", Day1));
	}
}
