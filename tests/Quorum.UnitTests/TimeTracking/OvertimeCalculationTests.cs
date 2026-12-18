using Quorum.Model.Common;
using Quorum.Services.Common;
using Quorum.Services.TimeTracking;

namespace Quorum.UnitTests.TimeTracking;

public class OvertimeCalculationTests
{
	// Monday 13 to Sunday 19 July 2026.
	private static readonly DateOnly Monday = new(2026, 7, 13);
	private static readonly Guid Person = Guid.NewGuid();

	private static PersonCalendar Calendar(IEnumerable<CalendarHoliday>? holidays = null, IEnumerable<AbsenceCalendar>? absences = null) =>
		new(Person, 8m, WorkCalendarCalculation.Calculate(Monday, Monday.AddDays(6), WorkDays.MondayToFriday, 8m, holidays ?? [], absences ?? []));

	[Fact]
	public void Excess_over_the_workday_on_a_working_day()
	{
		var result = OvertimeCalculation.Calculate(Calendar(), new Dictionary<DateOnly, decimal> { [Monday] = 10m, [Monday.AddDays(1)] = 7m });
		Assert.Equal(2m, result.OvertimeHours);
		Assert.Equal(17m, result.LoggedHours);
		Assert.Equal(40m, result.ExpectedHours);
		Assert.Equal(2, result.Days.Count);
	}

	[Fact]
	public void Everything_on_a_weekend_or_holiday_is_overtime()
	{
		var holiday = Monday.AddDays(2);
		var result = OvertimeCalculation.Calculate(Calendar([new CalendarHoliday(holiday, "Feriado")]),
			new Dictionary<DateOnly, decimal> { [holiday] = 3m, [Monday.AddDays(5)] = 4m });
		Assert.Equal(7m, result.OvertimeHours);
		Assert.All(result.Days, d => Assert.False(d.IsWorkingDay));
	}

	[Fact]
	public void The_summary_splits_working_day_excess_from_non_working_day_hours()
	{
		var holiday = Monday.AddDays(2);
		var result = OvertimeCalculation.Calculate(Calendar([new CalendarHoliday(holiday, "Feriado")]),
			new Dictionary<DateOnly, decimal> { [Monday] = 10m, [holiday] = 3m, [Monday.AddDays(3)] = 7m, [Monday.AddDays(5)] = 1.5m });
		Assert.Equal(2m, result.WorkingDayExcess);
		Assert.Equal(4.5m, result.NonWorkingDayHours);
		Assert.Equal(6.5m, result.OvertimeHours);
		Assert.Equal(DayType.Holiday, result.Days.Single(d => d.Date == holiday).DayType);
	}

	[Fact]
	public void Half_day_absence_expects_half_a_workday()
	{
		var result = OvertimeCalculation.Calculate(Calendar(absences: [new AbsenceCalendar(Monday, Monday, true)]),
			new Dictionary<DateOnly, decimal> { [Monday] = 5m });
		Assert.Equal(1m, result.OvertimeHours);
	}

	[Fact]
	public void Incomplete_days_are_working_days_below_the_expected_hours()
	{
		var calendar = Calendar();
		var hours = new Dictionary<DateOnly, decimal> { [Monday] = 8m, [Monday.AddDays(1)] = 4m };
		Assert.Equal([Monday.AddDays(1), Monday.AddDays(2)], HoursRules.IncompleteDays(calendar, hours, Monday.AddDays(2)));
	}
}
