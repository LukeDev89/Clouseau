using Quorum.Model.Common;
using Quorum.Services.Common;

namespace Quorum.UnitTests.Common;

public class WorkCalendarTests
{
	// Week from Monday 13 to Sunday 19 July 2026.
	private static readonly DateOnly Monday = new(2026, 7, 13);
	private static readonly DateOnly Sunday = new(2026, 7, 19);

	[Fact]
	public void Plain_week_has_five_working_days()
	{
		var days = WorkCalendarCalculation.Calculate(Monday, Sunday, WorkDays.MondayToFriday, 8m, [], []);
		Assert.Equal(7, days.Count);
		Assert.Equal(5, days.Count(d => d.IsWorking));
		Assert.Equal(40m, days.Sum(d => d.ExpectedHours));
		Assert.Equal(DayType.NonWorking, days[^1].Type);
	}

	[Fact]
	public void National_holiday_is_not_a_working_day()
	{
		var days = WorkCalendarCalculation.Calculate(Monday, Sunday, WorkDays.MondayToFriday, 8m, [new CalendarHoliday(Monday.AddDays(2), "Feriado")], []);
		Assert.Equal(DayType.Holiday, days[2].Type);
		Assert.Equal("Feriado", days[2].Detail);
		Assert.Equal(32m, days.Sum(d => d.ExpectedHours));
	}

	[Theory]
	[InlineData("Córdoba", DayType.Holiday)]
	[InlineData("córdoba", DayType.Holiday)]
	[InlineData("Mendoza", DayType.Working)]
	[InlineData(null, DayType.Working)]
	public void Provincial_holiday_only_applies_in_its_province(string? province, DayType expected)
	{
		var holiday = new CalendarHoliday(Monday, "Feriado provincial", "Córdoba");
		var days = WorkCalendarCalculation.Calculate(Monday, Monday, WorkDays.MondayToFriday, 8m, [holiday], [], province);
		Assert.Equal(expected, days[0].Type);
	}

	[Fact]
	public void Full_and_half_day_absences_subtract_hours()
	{
		var absences = new[]
		{
			new AbsenceCalendar(Monday, Monday.AddDays(1), false, "Vacaciones"),
			new AbsenceCalendar(Monday.AddDays(3), Monday.AddDays(3), true, "Examen"),
		};
		var days = WorkCalendarCalculation.Calculate(Monday, Sunday, WorkDays.MondayToFriday, 8m, [], absences);
		Assert.Equal(DayType.Absence, days[0].Type);
		Assert.Equal(DayType.Absence, days[1].Type);
		Assert.Equal(DayType.HalfDay, days[3].Type);
		Assert.Equal(4m, days[3].ExpectedHours);
		Assert.Equal(20m, days.Sum(d => d.ExpectedHours));
		Assert.Equal(2.5m, days.Sum(d => d.WorkingFraction));
	}

	[Fact]
	public void Absences_and_holidays_are_absence_hours_never_expected_hours()
	{
		var absences = new[]
		{
			new AbsenceCalendar(Monday, Monday, false, "Vacaciones"),
			new AbsenceCalendar(Monday.AddDays(3), Monday.AddDays(3), true, "Examen"),
			// An absence over the weekend takes no hours of the workday.
			new AbsenceCalendar(Sunday, Sunday, false, "Vacaciones"),
		};
		var holidays = new[] { new CalendarHoliday(Monday.AddDays(2), "Feriado") };
		var days = WorkCalendarCalculation.Calculate(Monday, Sunday, WorkDays.MondayToFriday, 8m, holidays, absences);
		var calendar = new PersonCalendar(Guid.NewGuid(), 8m, days);

		Assert.Equal([8m, 0m, 8m, 4m, 0m, 0m, 0m], days.Select(d => d.AbsenceHours));
		Assert.Equal(20m, calendar.ExpectedHours);
		Assert.Equal(20m, calendar.AbsenceHours);
		// The workday of the week is always expected plus absences: nothing is counted twice or lost.
		Assert.Equal(40m, calendar.ContractHours);
	}

	[Fact]
	public void Out_of_contract_days_are_neither_expected_nor_absence()
	{
		var days = WorkCalendarCalculation.Calculate(Monday, Sunday, WorkDays.MondayToFriday, 8m, [], [new AbsenceCalendar(Monday, Sunday, false, "Licencia")],
			hire: Monday.AddDays(2));
		var calendar = new PersonCalendar(Guid.NewGuid(), 8m, days);
		Assert.Equal(0m, calendar.ExpectedHours);
		Assert.Equal(24m, calendar.AbsenceHours);
	}

	[Fact]
	public void Holiday_wins_over_absence()
	{
		var days = WorkCalendarCalculation.Calculate(Monday, Monday, WorkDays.MondayToFriday, 8m,
			[new CalendarHoliday(Monday, "Feriado")], [new AbsenceCalendar(Monday, Monday, false, "Vacaciones")]);
		Assert.Equal(DayType.Holiday, days[0].Type);
	}

	[Fact]
	public void Days_before_hire_and_after_exit_do_not_count()
	{
		var days = WorkCalendarCalculation.Calculate(Monday, Sunday, WorkDays.MondayToFriday, 8m, [], [], hire: Monday.AddDays(1), exit: Monday.AddDays(3));
		Assert.Equal(DayType.OutOfContract, days[0].Type);
		Assert.Equal(DayType.OutOfContract, days[4].Type);
		Assert.Equal(3, days.Count(d => d.IsWorking));
	}

	[Fact]
	public void Monday_to_saturday_work_week_counts_saturday()
	{
		var week = WorkDays.MondayToFriday | WorkDays.Saturday;
		var days = WorkCalendarCalculation.Calculate(Monday, Sunday, week, 6m, [], []);
		Assert.Equal(6, days.Count(d => d.IsWorking));
		Assert.Equal(36m, days.Sum(d => d.ExpectedHours));
	}

	[Fact]
	public void Inverted_range_has_no_days()
	{
		Assert.Empty(WorkCalendarCalculation.Calculate(Sunday, Monday, WorkDays.MondayToFriday, 8m, [], []));
	}
}
