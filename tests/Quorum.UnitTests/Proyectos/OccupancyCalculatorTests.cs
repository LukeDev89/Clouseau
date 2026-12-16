using Quorum.Contracts.Proyectos;
using Quorum.Model.Comun;
using Quorum.Services.Comun;
using Quorum.Services.Proyectos;

namespace Quorum.UnitTests.Proyectos;

public class OccupancyCalculatorTests
{
	private static readonly Guid Person = Guid.NewGuid();
	private static readonly Guid Alpha = Guid.NewGuid();
	private static readonly Guid Beta = Guid.NewGuid();

	/// <summary>March 2026: 22 working days Monday to Friday, 8 hours, no holidays.</summary>
	private static IReadOnlyList<DiaCalendario> March(params FeriadoCalendario[] holidays) =>
		CalendarioLaboralCalculo.Calcular(new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31), WorkDays.MondayToFriday, 8m, holidays, []);

	[Fact]
	public void Capacity_comes_from_the_working_calendar()
	{
		var result = OccupancyCalculator.Calculate(Person, "Ana", null, March(new FeriadoCalendario(new DateOnly(2026, 3, 24), "Memoria")), [], []);
		Assert.Equal(21 * 8m, result.CapacityHours);
		Assert.Equal(0m, result.PlannedHours);
		Assert.False(result.IsOverallocated);
	}

	[Fact]
	public void Planned_hours_are_capacity_times_the_planned_percent_of_each_assignment()
	{
		var assignments = new[]
		{
			new OccupancyAssignment(Alpha, "ALFA", "Alfa", new DateOnly(2026, 1, 1), null, 50m),
			new OccupancyAssignment(Beta, "BETA", "Beta", new DateOnly(2026, 1, 1), null, 25m),
		};
		var result = OccupancyCalculator.Calculate(Person, "Ana", "Dev", March(), assignments, []);
		Assert.Equal(176m, result.CapacityHours);
		Assert.Equal(132m, result.PlannedHours);
		Assert.Equal(75m, result.PlannedPercent);
		Assert.False(result.IsOverallocated);
		Assert.Equal(88m, result.Projects.Single(p => p.ProjectId == Alpha).PlannedHours);
	}

	[Fact]
	public void An_assignment_that_starts_mid_month_only_counts_from_its_start()
	{
		// From Monday 16: 12 working days.
		var assignments = new[] { new OccupancyAssignment(Alpha, "ALFA", "Alfa", new DateOnly(2026, 3, 16), null, 100m) };
		var result = OccupancyCalculator.Calculate(Person, "Ana", null, March(), assignments, []);
		Assert.Equal(12 * 8m, result.PlannedHours);
	}

	[Fact]
	public void Simultaneous_assignments_over_one_hundred_percent_raise_the_alert()
	{
		var assignments = new[]
		{
			new OccupancyAssignment(Alpha, "ALFA", "Alfa", new DateOnly(2026, 1, 1), null, 80m),
			new OccupancyAssignment(Beta, "BETA", "Beta", new DateOnly(2026, 3, 30), new DateOnly(2026, 3, 31), 40m),
		};
		var result = OccupancyCalculator.Calculate(Person, "Ana", null, March(), assignments, []);
		Assert.True(result.IsOverallocated);
		Assert.True(result.PlannedPercent < 100m);
	}

	[Fact]
	public void Loaded_hours_include_projects_without_assignment()
	{
		var assignments = new[] { new OccupancyAssignment(Alpha, "ALFA", "Alfa", new DateOnly(2026, 1, 1), null, 100m) };
		var entries = new[]
		{
			new OccupancyEntry(Alpha, new DateOnly(2026, 3, 2), 6m),
			new OccupancyEntry(Beta, new DateOnly(2026, 3, 2), 2m),
		};
		var result = OccupancyCalculator.Calculate(Person, "Ana", null, March(), assignments, entries);
		Assert.Equal(8m, result.LoadedHours);
		Assert.Equal(2, result.Projects.Count);
		Assert.Equal(2m, result.Projects.Single(p => p.ProjectId == Beta).LoadedHours);
		Assert.Equal(Math.Round(8m / 176m * 100m, 2), result.LoadedPercent);
	}

	[Fact]
	public void Without_capacity_the_percentages_are_empty()
	{
		var none = CalendarioLaboralCalculo.Calcular(new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31), WorkDays.MondayToFriday, 8m, [], [], ingreso: new DateOnly(2026, 4, 1));
		var result = OccupancyCalculator.Calculate(Person, "Ana", null, none, [], []);
		Assert.Equal(0m, result.CapacityHours);
		Assert.Null(result.PlannedPercent);
		Assert.Null(result.LoadedPercent);
	}

	[Fact]
	public void The_hours_summary_compares_against_the_budget()
	{
		var summary = ProjectHoursCalculator.Summarize(200m,
			[new HoursByMonthDto(2026, 2, 30m, 20m), new HoursByMonthDto(2026, 1, 20m, 20m)],
			[new HoursByPersonDto(Person, "Ana", 50m, 40m)],
			new DateOnly(2026, 1, 5), new DateOnly(2026, 2, 27));
		Assert.Equal(50m, summary.LoadedHours);
		Assert.Equal(40m, summary.BillableHours);
		Assert.Equal(25m, summary.ConsumedPercent);
		Assert.Equal(150m, summary.RemainingHours);
		Assert.Equal(1, summary.ByMonth[0].Month);

		var noBudget = ProjectHoursCalculator.Summarize(null, [], [], null, null);
		Assert.Null(noBudget.ConsumedPercent);
		Assert.Null(noBudget.RemainingHours);
	}
}
