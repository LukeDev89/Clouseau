using Quorum.Services.Common;
using Quorum.Services.Reports.Calculation;

namespace Quorum.UnitTests.Reports;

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
		var holidays = new[] { new CalendarHoliday(new DateOnly(2026, 12, 8), "Inmaculada"), new CalendarHoliday(new DateOnly(2026, 12, 25), "Navidad") };
		var absences = new[] { new AbsenceCalendar(new DateOnly(2026, 12, 14), new DateOnly(2026, 12, 16), false) };
		var days = WorkCalendarCalculation.Calculate(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31), Quorum.Model.Common.WorkDays.MondayToFriday, 8m, holidays, absences);
		var capacity = days.Sum(d => d.ExpectedHours);

		Assert.Equal(144m, capacity); // (23 - 2 - 3) * 8
		Assert.Equal(83.33m, WorkloadCalculator.OccupancyPercent(120m, capacity));
	}
}
