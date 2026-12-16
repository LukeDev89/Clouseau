using Quorum.Services.Sistema;

namespace Quorum.UnitTests.Sistema;

public class FeriadosTests
{
	[Fact]
	public void Hay_feriados_de_2026_y_2027_sin_repetir_fechas()
	{
		var fechas = DatabaseInitializer.ArgentinaHolidays.Select(h => h.Date).ToList();
		Assert.Equal(fechas.Count, fechas.Distinct().Count());
		Assert.Contains(fechas, d => d.Year == 2026);
		Assert.Contains(fechas, d => d.Year == 2027);
	}

	[Theory]
	[InlineData(2026, 3, 24)]
	[InlineData(2026, 7, 9)]
	[InlineData(2026, 12, 25)]
	[InlineData(2027, 5, 25)]
	public void Incluye_los_feriados_inamovibles(int year, int month, int day)
	{
		Assert.Contains(DatabaseInitializer.ArgentinaHolidays, h => h.Date == new DateOnly(year, month, day));
	}

	[Fact]
	public void Los_trasladables_caen_en_lunes()
	{
		// Güemes y San Martín se trasladan al lunes (Ley 27.399).
		Assert.Equal(DayOfWeek.Monday, new DateOnly(2026, 6, 15).DayOfWeek);
		Assert.Contains(DatabaseInitializer.ArgentinaHolidays, h => h.Date == new DateOnly(2026, 6, 15));
		Assert.Contains(DatabaseInitializer.ArgentinaHolidays, h => h.Date == new DateOnly(2027, 8, 16));
	}
}
