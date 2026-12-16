using Quorum.Services.Comun;
using Quorum.Services.Reportes.Calculation;

namespace Quorum.UnitTests.Reportes;

public class WorkloadCalculatorTests
{
	[Fact]
	public void Overtime_is_excess_on_working_days_plus_everything_on_non_working_days()
	{
		var calendar = new[]
		{
			new DiaCalendario(new DateOnly(2026, 12, 7), TipoDia.Habil, 8m),
			new DiaCalendario(new DateOnly(2026, 12, 8), TipoDia.Feriado, 0m, "Inmaculada Concepción"),
			new DiaCalendario(new DateOnly(2026, 12, 9), TipoDia.MedioDia, 4m, "Trámite"),
			new DiaCalendario(new DateOnly(2026, 12, 10), TipoDia.Habil, 8m),
			new DiaCalendario(new DateOnly(2026, 12, 12), TipoDia.NoLaborable, 0m),
			new DiaCalendario(new DateOnly(2026, 12, 13), TipoDia.NoLaborable, 0m),
		};
		var hours = new Dictionary<DateOnly, decimal>
		{
			[new DateOnly(2026, 12, 7)] = 10m, // +2
			[new DateOnly(2026, 12, 8)] = 3m, // holiday: +3
			[new DateOnly(2026, 12, 9)] = 6m, // half day: +2
			[new DateOnly(2026, 12, 10)] = 7m, // incomplete: 0
			[new DateOnly(2026, 12, 12)] = 1.5m, // saturday: +1.5
		};

		var summary = WorkloadCalculator.Overtime(calendar, hours);

		Assert.Equal(4m, summary.WorkingDayExcess);
		Assert.Equal(4.5m, summary.NonWorkingDayHours);
		Assert.Equal(8.5m, summary.Total);
		Assert.Equal(4, summary.Days.Count);
		Assert.DoesNotContain(summary.Days, d => d.Date == new DateOnly(2026, 12, 10));
	}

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
