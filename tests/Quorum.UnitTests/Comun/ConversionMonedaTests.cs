using Quorum.Model.Sistema;
using Quorum.Services.Comun;

namespace Quorum.UnitTests.Comun;

public class ConversionMonedaTests
{
	private static readonly DateOnly Dia1 = new(2026, 7, 1);
	private static readonly DateOnly Dia5 = new(2026, 7, 5);

	private static readonly CurrencyRate[] Cotizaciones =
	[
		new() { Date = Dia1, FromCurrency = "USD", ToCurrency = "ARS", Rate = 1000m },
		new() { Date = Dia5, FromCurrency = "USD", ToCurrency = "ARS", Rate = 1100m },
		new() { Date = Dia1, FromCurrency = "EUR", ToCurrency = "ARS", Rate = 1200m },
	];

	[Fact]
	public void La_misma_moneda_tiene_tasa_uno()
	{
		Assert.Equal(1m, ConversionMoneda.Tasa([], "ARS", "ars", Dia1));
	}

	[Fact]
	public void Usa_la_cotizacion_directa_del_dia_o_la_ultima_anterior()
	{
		Assert.Equal(1000m, ConversionMoneda.Tasa(Cotizaciones, "USD", "ARS", Dia1));
		Assert.Equal(1000m, ConversionMoneda.Tasa(Cotizaciones, "USD", "ARS", Dia1.AddDays(3)));
		Assert.Equal(1100m, ConversionMoneda.Tasa(Cotizaciones, "USD", "ARS", Dia5.AddDays(30)));
	}

	[Fact]
	public void Sin_cotizacion_anterior_no_hay_tasa()
	{
		Assert.Null(ConversionMoneda.Tasa(Cotizaciones, "USD", "ARS", Dia1.AddDays(-1)));
		Assert.Null(ConversionMoneda.Convertir(Cotizaciones, 10m, "USD", "ARS", Dia1.AddDays(-1)));
	}

	[Fact]
	public void La_inversa_sale_de_la_directa()
	{
		Assert.Equal(0.001m, ConversionMoneda.Tasa(Cotizaciones, "ARS", "USD", Dia1));
		Assert.Equal(10m, ConversionMoneda.Convertir(Cotizaciones, 10_000m, "ARS", "USD", Dia1));
	}

	[Fact]
	public void Entre_dos_monedas_extranjeras_cruza_por_pesos()
	{
		Assert.Equal(1.2m, ConversionMoneda.Tasa(Cotizaciones, "EUR", "USD", Dia1));
		Assert.Equal(120m, ConversionMoneda.Convertir(Cotizaciones, 100m, "EUR", "USD", Dia1));
	}

	[Fact]
	public void Convertir_redondea_a_dos_decimales()
	{
		Assert.Equal(12345.52m, ConversionMoneda.Convertir([new CurrencyRate { Date = Dia1, FromCurrency = "USD", ToCurrency = "ARS", Rate = 1000.123456m }], 12.344m, "USD", "ARS", Dia1));
	}
}
