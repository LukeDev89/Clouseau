namespace Quorum.Services.Reportes.Calculation;

/// <summary>
/// Pure workload formulas (docs/ESPECIFICACION.md): occupancy person/month = billable hours charged / capacity (working days * workday - absences).
/// </summary>
public static class WorkloadCalculator
{
	/// <summary>Occupancy % = billable hours / capacity. Null without capacity.</summary>
	public static decimal? OccupancyPercent(decimal billableHours, decimal capacityHours) =>
		capacityHours <= 0 ? null : Math.Round(billableHours / capacityHours * 100m, 2, MidpointRounding.AwayFromZero);

	/// <summary>Percentage (2 decimals) of a part over a total. Null when the total is 0.</summary>
	public static decimal? Percent(decimal part, decimal? total) =>
		total is not > 0 ? null : Math.Round(part / total.Value * 100m, 2, MidpointRounding.AwayFromZero);
}
