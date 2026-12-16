using Quorum.Services.Comun;
using Quorum.Services.Reportes.Calculation;

namespace Quorum.UnitTests.Reportes;

public class WorkloadCalculatorTests
{
	[Fact]
	public void Occupancy_is_billable_hours_over_capacity()
	{
		Assert.Equal(75m, WorkloadCalculator.OccupancyPercent(120m, 160m));
		Assert.Equal(112.5m, WorkloadCalculator.OccupancyPercent(180m, 160m));
		Assert.Null(WorkloadCalculator.OccupancyPercent(10m, 0m));
	}

	[Fact]
	public void Capacity_comes_from_the_calendar_without_holidays_or_absences()
	{
		// December 2026, Monday to Friday, 8 h: 23 working days, minus the 8th and the 25th (holidays) and a 3 day absence.
		var feriados = new[] { new FeriadoCalendario(new DateOnly(2026, 12, 8), "Inmaculada"), new FeriadoCalendario(new DateOnly(2026, 12, 25), "Navidad") };
		var ausencias = new[] { new AusenciaCalendario(new DateOnly(2026, 12, 14), new DateOnly(2026, 12, 16), false) };
		var dias = CalendarioLaboralCalculo.Calcular(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31), Quorum.Model.Comun.WorkDays.MondayToFriday, 8m, feriados, ausencias);
		var capacity = dias.Sum(d => d.HorasEsperadas);

		Assert.Equal(144m, capacity); // (23 - 2 - 3) * 8
		Assert.Equal(83.33m, WorkloadCalculator.OccupancyPercent(120m, capacity));
	}
}
