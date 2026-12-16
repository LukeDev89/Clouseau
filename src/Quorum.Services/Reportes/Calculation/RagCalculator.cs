using Quorum.Model.Reportes;

namespace Quorum.Services.Reportes.Calculation;

/// <summary>Status of one factor for the overall computation.</summary>
/// <param name="HasData">False when an automatic factor could not be computed: it is left out of the overall status.</param>
public sealed record RagFactorResult(RagStatus Status, decimal Weight, bool HasData = true);

/// <summary>
/// Pure RAG formulas (docs/ESPECIFICACION.md, Fórmulas). Metric values are percentage points (OverdueItems: item count); the thresholds of
/// <see cref="RagFactor"/> use the same unit. Null = not enough data to compute the metric.
/// </summary>
public static class RagCalculator
{
	/// <summary>Default thresholds of each metric (the seed uses the same values).</summary>
	public static (decimal Amber, decimal Red) DefaultThresholds(RagMetric metric) => metric switch
	{
		RagMetric.HoursDeviation => (10m, 25m),
		RagMetric.ContractConsumption => (10m, 25m),
		RagMetric.SprintProgress => (-15m, -30m),
		RagMetric.Margin => (20m, 10m),
		RagMetric.OverdueItems => (1m, 5m),
		_ => throw new ArgumentOutOfRangeException(nameof(metric), metric, null),
	};

	/// <summary>True when a higher value is worse (deviation, consumption, overdue items).</summary>
	public static bool HigherIsWorse(RagMetric metric) => metric is RagMetric.HoursDeviation or RagMetric.ContractConsumption or RagMetric.OverdueItems;

	/// <summary>
	/// Status of a metric value. Deviation and consumption: amber above the amber threshold, red above the red one. Sprint progress and margin:
	/// amber below the amber threshold, red below the red one. Overdue items: amber from the amber threshold (inclusive), red from the red one.
	/// </summary>
	public static RagStatus Evaluate(RagMetric metric, decimal value, decimal? amberThreshold = null, decimal? redThreshold = null)
	{
		var defaults = DefaultThresholds(metric);
		var amber = amberThreshold ?? defaults.Amber;
		var red = redThreshold ?? defaults.Red;
		bool isRed;
		bool isAmber;
		if (metric == RagMetric.OverdueItems)
		{
			isRed = value >= red;
			isAmber = value >= amber;
		}
		else if (HigherIsWorse(metric))
		{
			isRed = value > red;
			isAmber = value > amber;
		}
		else
		{
			isRed = value < red;
			isAmber = value < amber;
		}
		if (isRed)
			return RagStatus.Red;
		return isAmber ? RagStatus.Amber : RagStatus.Green;
	}

	/// <summary>
	/// Overall computed status = worst weighted status: any red with weight &gt;= 1 makes it red; otherwise amber if there is an amber (a red with
	/// weight below 1 only counts as amber). Factors with weight 0 or without data do not count.
	/// </summary>
	public static RagStatus Overall(IEnumerable<RagFactorResult> factors)
	{
		var counted = factors.Where(f => f.HasData && f.Weight > 0).ToList();
		if (counted.Any(f => f.Status == RagStatus.Red && f.Weight >= 1m))
			return RagStatus.Red;
		if (counted.Any(f => f.Status is RagStatus.Red or RagStatus.Amber))
			return RagStatus.Amber;
		return RagStatus.Green;
	}

	/// <summary>
	/// HoursDeviation = (hours charged / budgeted hours) - progress of Done items by estimate, in percentage points.
	/// Null without budget or without estimates.
	/// </summary>
	public static decimal? HoursDeviation(decimal chargedHours, decimal? budgetHours, decimal doneEstimate, decimal totalEstimate)
	{
		if (budgetHours is not > 0 || totalEstimate <= 0)
			return null;
		return Points(chargedHours / budgetHours.Value - doneEstimate / totalEstimate);
	}

	/// <summary>
	/// ContractConsumption = (hours of the month / contracted hours of the month) - fraction of the month elapsed, in percentage points.
	/// Null without contracted monthly hours.
	/// </summary>
	public static decimal? ContractConsumption(decimal monthHours, decimal? contractedMonthlyHours, decimal monthElapsedFraction)
	{
		if (contractedMonthlyHours is not > 0)
			return null;
		return Points(monthHours / contractedMonthlyHours.Value - monthElapsedFraction);
	}

	/// <summary>Fraction of the month elapsed at the reference date (calendar days, the reference day included).</summary>
	public static decimal MonthElapsedFraction(DateOnly reference) =>
		Math.Round(reference.Day / (decimal)DateTime.DaysInMonth(reference.Year, reference.Month), 6);

	/// <summary>
	/// SprintProgress = % of the sprint estimate that is Done - % of the sprint time elapsed (both days inclusive), in percentage points.
	/// Null without estimate.
	/// </summary>
	public static decimal? SprintProgress(decimal doneEstimate, decimal totalEstimate, DateOnly sprintStart, DateOnly sprintEnd, DateOnly reference)
	{
		if (totalEstimate <= 0 || sprintEnd < sprintStart)
			return null;
		var totalDays = sprintEnd.DayNumber - sprintStart.DayNumber + 1m;
		var elapsedDays = Math.Clamp(reference.DayNumber - sprintStart.DayNumber + 1m, 0m, totalDays);
		return Points(doneEstimate / totalEstimate - elapsedDays / totalDays);
	}

	/// <summary>Margin % = (revenue - cost) / revenue. Null without revenue.</summary>
	public static decimal? MarginPercent(decimal revenue, decimal totalCost) =>
		revenue <= 0 ? null : Points((revenue - totalCost) / revenue);

	private static decimal Points(decimal fraction) => Math.Round(fraction * 100m, 2, MidpointRounding.AwayFromZero);
}
