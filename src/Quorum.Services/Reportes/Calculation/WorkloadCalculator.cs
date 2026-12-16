namespace Quorum.Services.Reportes.Calculation;

/// <summary>Overtime of one day: excess over the expected hours on a working day, everything on a non-working day.</summary>
public sealed record OvertimeDay(DateOnly Date, TipoDia DayType, decimal ExpectedHours, decimal Hours, decimal OvertimeHours)
{
	public bool IsWorkingDay => DayType is TipoDia.Habil or TipoDia.MedioDia;
}

/// <summary>Overtime of a person in a range.</summary>
public sealed record OvertimeSummary(decimal WorkingDayExcess, decimal NonWorkingDayHours, IReadOnlyList<OvertimeDay> Days)
{
	public decimal Total => WorkingDayExcess + NonWorkingDayHours;
}

/// <summary>
/// Pure workload formulas (docs/ESPECIFICACION.md): overtime = excess over the workday on a working day + everything charged on a non-working day;
/// occupancy person/month = billable hours charged / capacity (working days * workday - absences).
/// </summary>
public static class WorkloadCalculator
{
	/// <summary>Overtime of one day. A working day with a half-day absence expects half a workday.</summary>
	public static OvertimeDay OvertimeOf(DiaCalendario day, decimal hours)
	{
		var overtime = day.EsHabil ? Math.Max(0m, hours - day.HorasEsperadas) : hours;
		return new OvertimeDay(day.Fecha, day.Tipo, day.HorasEsperadas, hours, overtime);
	}

	/// <summary>Overtime of a person: only the days with overtime are listed.</summary>
	public static OvertimeSummary Overtime(IEnumerable<DiaCalendario> calendar, IReadOnlyDictionary<DateOnly, decimal> hoursByDay)
	{
		var days = calendar
			.Select(d => OvertimeOf(d, hoursByDay.GetValueOrDefault(d.Fecha)))
			.Where(d => d.OvertimeHours > 0)
			.ToList();
		return new OvertimeSummary(
			days.Where(d => d.IsWorkingDay).Sum(d => d.OvertimeHours),
			days.Where(d => !d.IsWorkingDay).Sum(d => d.OvertimeHours),
			days);
	}

	/// <summary>Occupancy % = billable hours / capacity. Null without capacity.</summary>
	public static decimal? OccupancyPercent(decimal billableHours, decimal capacityHours) =>
		capacityHours <= 0 ? null : Math.Round(billableHours / capacityHours * 100m, 2, MidpointRounding.AwayFromZero);

	/// <summary>Percentage (2 decimals) of a part over a total. Null when the total is 0.</summary>
	public static decimal? Percent(decimal part, decimal? total) =>
		total is not > 0 ? null : Math.Round(part / total.Value * 100m, 2, MidpointRounding.AwayFromZero);
}
