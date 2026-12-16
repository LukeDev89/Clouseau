using Quorum.Model.Reportes;
using Quorum.Services.Reportes;
using Quorum.Services.Reportes.Calculation;

namespace Quorum.UnitTests.Reportes;

public class RagCalculatorTests
{
	[Theory]
	[InlineData(50, 45, 5)] // 50 % consumed, 45 % done
	[InlineData(60, 40, 20)]
	[InlineData(80, 40, 40)]
	public void Hours_deviation_is_consumed_budget_minus_done_progress_in_points(decimal charged, decimal done, decimal expected)
	{
		Assert.Equal(expected, RagCalculator.HoursDeviation(charged, 100m, done, 100m));
	}

	[Fact]
	public void Hours_deviation_without_budget_or_estimates_has_no_data()
	{
		Assert.Null(RagCalculator.HoursDeviation(60m, null, 40m, 100m));
		Assert.Null(RagCalculator.HoursDeviation(60m, 0m, 40m, 100m));
		Assert.Null(RagCalculator.HoursDeviation(60m, 100m, 0m, 0m));
	}

	[Theory]
	[InlineData(5, RagStatus.Green)]
	[InlineData(10, RagStatus.Green)] // amber is strictly above 10
	[InlineData(20, RagStatus.Amber)]
	[InlineData(25, RagStatus.Amber)]
	[InlineData(25.01, RagStatus.Red)]
	public void Hours_deviation_uses_default_thresholds_10_and_25(decimal value, RagStatus expected)
	{
		Assert.Equal(expected, RagCalculator.Evaluate(RagMetric.HoursDeviation, value));
	}

	[Fact]
	public void Contract_consumption_compares_month_hours_against_elapsed_month()
	{
		// 90 of 160 h = 56.25 % with half the month elapsed: +6.25 points.
		Assert.Equal(6.25m, RagCalculator.ContractConsumption(90m, 160m, 0.5m));
		Assert.Equal(25m, RagCalculator.ContractConsumption(120m, 160m, 0.5m));
		Assert.Equal(26m, RagCalculator.ContractConsumption(121.6m, 160m, 0.5m));
		Assert.Null(RagCalculator.ContractConsumption(90m, null, 0.5m));

		Assert.Equal(RagStatus.Green, RagCalculator.Evaluate(RagMetric.ContractConsumption, 6.25m));
		Assert.Equal(RagStatus.Amber, RagCalculator.Evaluate(RagMetric.ContractConsumption, 25m));
		Assert.Equal(RagStatus.Red, RagCalculator.Evaluate(RagMetric.ContractConsumption, 26m));
	}

	[Fact]
	public void Month_elapsed_counts_calendar_days_including_the_reference()
	{
		Assert.Equal(0.483871m, RagCalculator.MonthElapsedFraction(new DateOnly(2026, 12, 15)));
		Assert.Equal(1m, RagCalculator.MonthElapsedFraction(new DateOnly(2026, 2, 28)));
	}

	[Fact]
	public void Sprint_progress_is_done_estimate_minus_elapsed_time()
	{
		var start = new DateOnly(2026, 12, 1);
		var end = new DateOnly(2026, 12, 14);
		// 20 of 80 h done (25 %) at day 7 of 14 (50 %): -25 points, amber.
		var middle = RagCalculator.SprintProgress(20m, 80m, start, end, new DateOnly(2026, 12, 7));
		Assert.Equal(-25m, middle);
		Assert.Equal(RagStatus.Amber, RagCalculator.Evaluate(RagMetric.SprintProgress, middle!.Value));

		// Last day of the sprint: -75 points, red.
		var last = RagCalculator.SprintProgress(20m, 80m, start, end, end);
		Assert.Equal(-75m, last);
		Assert.Equal(RagStatus.Red, RagCalculator.Evaluate(RagMetric.SprintProgress, last!.Value));

		// Ahead of time: green.
		Assert.Equal(RagStatus.Green, RagCalculator.Evaluate(RagMetric.SprintProgress, RagCalculator.SprintProgress(60m, 80m, start, end, new DateOnly(2026, 12, 7))!.Value));
		Assert.Null(RagCalculator.SprintProgress(0m, 0m, start, end, end));
	}

	[Theory]
	[InlineData(70000, RagStatus.Green)] // 30 %
	[InlineData(80000, RagStatus.Green)] // 20 %: amber is strictly below
	[InlineData(85000, RagStatus.Amber)] // 15 %
	[InlineData(95000, RagStatus.Red)] // 5 %
	public void Margin_is_red_below_10_and_amber_below_20(decimal cost, RagStatus expected)
	{
		var margin = RagCalculator.MarginPercent(100000m, cost)!.Value;
		Assert.Equal(expected, RagCalculator.Evaluate(RagMetric.Margin, margin));
	}

	[Fact]
	public void Margin_without_revenue_has_no_data() => Assert.Null(RagCalculator.MarginPercent(0m, 1000m));

	[Theory]
	[InlineData(0, RagStatus.Green)]
	[InlineData(1, RagStatus.Amber)]
	[InlineData(4, RagStatus.Amber)]
	[InlineData(5, RagStatus.Red)]
	public void Overdue_items_amber_from_one_and_red_from_five(decimal count, RagStatus expected)
	{
		Assert.Equal(expected, RagCalculator.Evaluate(RagMetric.OverdueItems, count));
	}

	[Fact]
	public void Configured_thresholds_replace_the_defaults()
	{
		Assert.Equal(RagStatus.Red, RagCalculator.Evaluate(RagMetric.HoursDeviation, 6m, 2m, 5m));
		Assert.Equal(RagStatus.Green, RagCalculator.Evaluate(RagMetric.Margin, 12m, 10m, 5m));
		Assert.Equal(RagStatus.Amber, RagCalculator.Evaluate(RagMetric.Margin, 8m, 10m, 5m));
	}

	[Fact]
	public void Red_factor_with_weight_one_makes_overall_red()
	{
		var overall = RagCalculator.Overall([new(RagStatus.Green, 1m), new(RagStatus.Red, 1m), new(RagStatus.Amber, 2m)]);
		Assert.Equal(RagStatus.Red, overall);
	}

	[Fact]
	public void Red_factor_with_weight_below_one_only_counts_as_amber()
	{
		Assert.Equal(RagStatus.Amber, RagCalculator.Overall([new(RagStatus.Green, 1m), new(RagStatus.Red, 0.5m)]));
	}

	[Fact]
	public void Any_amber_makes_overall_amber_and_otherwise_green()
	{
		Assert.Equal(RagStatus.Amber, RagCalculator.Overall([new(RagStatus.Green, 1m), new(RagStatus.Amber, 1m)]));
		Assert.Equal(RagStatus.Green, RagCalculator.Overall([new(RagStatus.Green, 1m), new(RagStatus.Green, 3m)]));
		Assert.Equal(RagStatus.Green, RagCalculator.Overall([]));
	}

	[Fact]
	public void Factors_without_data_or_weight_zero_do_not_count()
	{
		Assert.Equal(RagStatus.Green, RagCalculator.Overall([new(RagStatus.Green, 1m), new(RagStatus.Red, 1m, HasData: false), new(RagStatus.Red, 0m)]));
	}

	[Fact]
	public void Trend_compares_with_the_previous_report()
	{
		Assert.Equal("Improving", RagService.Trend(RagStatus.Green, RagStatus.Red));
		Assert.Equal("Worsening", RagService.Trend(RagStatus.Red, RagStatus.Amber));
		Assert.Equal("Stable", RagService.Trend(RagStatus.Amber, RagStatus.Amber));
		Assert.Equal("New", RagService.Trend(RagStatus.Amber, null));
		Assert.Equal("None", RagService.Trend(null, null));
	}

	[Fact]
	public void The_week_starts_on_monday()
	{
		Assert.Equal(new DateOnly(2026, 12, 14), RagService.WeekStartOf(new DateOnly(2026, 12, 14)));
		Assert.Equal(new DateOnly(2026, 12, 14), RagService.WeekStartOf(new DateOnly(2026, 12, 20)));
		Assert.Equal(new DateOnly(2026, 11, 30), RagService.WeekStartOf(new DateOnly(2026, 12, 1)));
	}
}
