using Quorum.Services.Reportes.Calculation;

namespace Quorum.UnitTests.Reportes;

public class ServiceReportCalculatorTests
{
	/// <summary>December 2026 weekdays (23) without the 8th and the 25th: 21 business days.</summary>
	private static List<DateOnly> BusinessDays()
	{
		var days = new List<DateOnly>();
		for (var d = new DateOnly(2026, 12, 1); d.Month == 12; d = d.AddDays(1))
		{
			if (d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && d.Day is not (8 or 25))
				days.Add(d);
		}
		return days;
	}

	private static readonly ServiceEntry[] Entries =
	[
		new(new DateOnly(2026, 12, 2), 8m, "Ana", "Desarrollo", "P1", "Portal"),
		new(new DateOnly(2026, 12, 3), 4m, "Juan", "QA", "P1", "Portal"),
		new(new DateOnly(2026, 12, 9), 10m, "Ana", "Desarrollo", "P2", "App"),
		new(new DateOnly(2026, 12, 15), 6m, "Ana", "Desarrollo", "P1", "Portal"),
		new(new DateOnly(2026, 11, 30), 9m, "Ana", "Desarrollo", "P1", "Portal"), // other month: ignored
	];

	[Fact]
	public void Month_totals_and_projection_by_business_days()
	{
		var sheet = ServiceReportCalculator.Build(new DateOnly(2026, 12, 20), 168m, Entries, BusinessDays(), new DateOnly(2026, 12, 15));

		Assert.Equal(new DateOnly(2026, 12, 1), sheet.Month);
		Assert.Equal(28m, sheet.Hours);
		Assert.Equal(16.67m, sheet.ConsumedPercent);
		Assert.Equal(140m, sheet.RemainingHours);
		Assert.Equal(21, sheet.BusinessDays);
		Assert.Equal(10, sheet.BusinessDaysElapsed);
		Assert.Equal(58.8m, sheet.ProjectedHours); // 28 / 10 * 21
		Assert.Equal(35m, sheet.ProjectedPercent);
	}

	[Fact]
	public void Weeks_start_on_monday_cut_to_the_month_with_the_expected_pace()
	{
		var sheet = ServiceReportCalculator.Build(new DateOnly(2026, 12, 1), 168m, Entries, BusinessDays(), new DateOnly(2026, 12, 15));

		Assert.Equal(5, sheet.Weeks.Count);
		var first = sheet.Weeks[0];
		Assert.Equal(new DateOnly(2026, 11, 30), first.WeekStart);
		Assert.Equal(new DateOnly(2026, 12, 1), first.From);
		Assert.Equal(new DateOnly(2026, 12, 6), first.To);
		Assert.Equal(12m, first.Hours);
		Assert.Equal(32m, first.ExpectedCumulativeHours); // 168 * 4 / 21

		Assert.Equal([12m, 22m, 28m, 28m, 28m], sheet.Weeks.Select(w => w.CumulativeHours));
		Assert.Equal([32m, 64m, 104m, 136m, 168m], sheet.Weeks.Select(w => w.ExpectedCumulativeHours!.Value));
		Assert.Equal(new DateOnly(2026, 12, 31), sheet.Weeks[^1].To);
	}

	[Fact]
	public void Hours_by_role_person_and_project()
	{
		var sheet = ServiceReportCalculator.Build(new DateOnly(2026, 12, 1), 168m, Entries, BusinessDays(), new DateOnly(2026, 12, 15));

		Assert.Equal(["Desarrollo", "QA"], sheet.Roles.Select(r => r.Role));
		Assert.Equal(24m, sheet.Roles[0].Hours);
		Assert.Equal(85.71m, sheet.Roles[0].SharePercent);
		Assert.Equal(14.29m, sheet.Roles[1].SharePercent);
		Assert.Equal(("Ana", 24m), (sheet.People[0].Person, sheet.People[0].Hours));
		Assert.Equal([("P1", 18m), ("P2", 10m)], sheet.Projects.Select(p => (p.Code, p.Hours)));
	}

	[Fact]
	public void A_closed_month_projects_what_was_charged_and_without_contract_there_are_no_percentages()
	{
		var sheet = ServiceReportCalculator.Build(new DateOnly(2026, 12, 1), null, Entries, BusinessDays(), new DateOnly(2027, 1, 10));

		Assert.Equal(28m, sheet.ProjectedHours);
		Assert.Equal(21, sheet.BusinessDaysElapsed);
		Assert.Null(sheet.ConsumedPercent);
		Assert.Null(sheet.RemainingHours);
		Assert.All(sheet.Weeks, w => Assert.Null(w.ExpectedCumulativeHours));
	}
}
