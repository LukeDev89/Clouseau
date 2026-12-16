using Quorum.Model.Horas;

namespace Quorum.Services.Horas;

/// <summary>Overtime of one person on one day.</summary>
/// <param name="ExpectedHours">Expected hours of the day (workday, half workday or 0).</param>
/// <param name="LoggedHours">Hours logged that day.</param>
/// <param name="OvertimeHours">Excess over the workday on a working day, or everything logged on a non working day.</param>
public sealed record OvertimeDay(Guid PersonId, DateOnly Date, TipoDia DayType, bool IsWorkingDay, decimal ExpectedHours, decimal LoggedHours, decimal OvertimeHours);

/// <summary>Overtime of one person in a range.</summary>
public sealed record OvertimeSummary(Guid PersonId, decimal LoggedHours, decimal ExpectedHours, decimal OvertimeHours, IReadOnlyList<OvertimeDay> Days)
{
	/// <summary>Excess over the workday on working days.</summary>
	public decimal WorkingDayExcess => Days.Where(d => d.IsWorkingDay).Sum(d => d.OvertimeHours);

	/// <summary>Everything logged on non working days.</summary>
	public decimal NonWorkingDayHours => Days.Where(d => !d.IsWorkingDay).Sum(d => d.OvertimeHours);
}

/// <summary>
/// Overtime as the spec defines it: excess over the workday on a working day plus everything logged on a non working day (weekend, holiday,
/// full day absence or outside the employment dates). A half day absence expects half a workday. Reused by Reportes (overtime report).
/// </summary>
public interface IOvertimeCalculator
{
	/// <summary>
	/// Overtime per person between <paramref name="from"/> and <paramref name="to"/> (inclusive). <paramref name="projectId"/> filters the
	/// logged hours of one project (the day still counts the expected hours of the person). Only days with hours are listed in
	/// <see cref="OvertimeSummary.Days"/>.
	/// </summary>
	Task<IReadOnlyDictionary<Guid, OvertimeSummary>> CalculateAsync(
		IReadOnlyCollection<Guid> personIds, DateOnly from, DateOnly to, Guid? projectId = null, CancellationToken cancellationToken = default);
}

/// <summary>Pure calculation (unit tested).</summary>
public static class OvertimeCalculation
{
	public static OvertimeDay Day(Guid personId, DiaCalendario day, decimal logged) =>
		new(personId, day.Fecha, day.Tipo, day.EsHabil, day.HorasEsperadas, logged,
			day.EsHabil ? Math.Max(0m, logged - day.HorasEsperadas) : logged);

	public static OvertimeSummary Calculate(CalendarioPersona calendar, IReadOnlyDictionary<DateOnly, decimal> hoursByDay)
	{
		var days = calendar.Dias
			.Where(d => hoursByDay.GetValueOrDefault(d.Fecha) > 0)
			.Select(d => Day(calendar.PersonId, d, hoursByDay[d.Fecha]))
			.ToList();
		return new OvertimeSummary(calendar.PersonId, days.Sum(d => d.LoggedHours), calendar.HorasEsperadas, days.Sum(d => d.OvertimeHours), days);
	}
}

public sealed class OvertimeCalculator(QuorumDbContext db, ICalendarioLaboral calendar) : IOvertimeCalculator
{
	public async Task<IReadOnlyDictionary<Guid, OvertimeSummary>> CalculateAsync(
		IReadOnlyCollection<Guid> personIds, DateOnly from, DateOnly to, Guid? projectId = null, CancellationToken cancellationToken = default)
	{
		var ids = personIds.Distinct().ToList();
		var entries = db.Set<TimeEntry>().AsNoTracking().Where(e => ids.Contains(e.PersonId) && e.Date >= from && e.Date <= to);
		if (projectId is { } p)
			entries = entries.Where(e => e.ProjectId == p);
		var hours = await entries
			.GroupBy(e => new { e.PersonId, e.Date })
			.Select(g => new { g.Key.PersonId, g.Key.Date, Hours = g.Sum(e => e.Hours) })
			.ToListAsync(cancellationToken);
		var calendars = await calendar.ObtenerAsync(ids, from, to, cancellationToken);
		return calendars.ToDictionary(c => c.Key, c => OvertimeCalculation.Calculate(c.Value,
			hours.Where(h => h.PersonId == c.Key).ToDictionary(h => h.Date, h => h.Hours)));
	}
}
