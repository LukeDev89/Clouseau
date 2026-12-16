namespace Quorum.Services.Reportes.Calculation;

/// <summary>Billable entry of the service report.</summary>
public sealed record ServiceEntry(DateOnly Date, decimal Hours, string Person, string Role, string ProjectCode, string ProjectName);

public sealed record ServiceWeek(DateOnly WeekStart, DateOnly From, DateOnly To, decimal Hours, decimal CumulativeHours, decimal? CumulativePercent, decimal? ExpectedCumulativeHours);

public sealed record ServiceRole(string Role, decimal Hours, decimal SharePercent);

public sealed record ServicePerson(string Person, string Role, decimal Hours);

public sealed record ServiceProject(string Code, string Name, decimal Hours);

public sealed record ServiceSheet(
	DateOnly Month,
	decimal? ContractedHours,
	decimal Hours,
	decimal? ConsumedPercent,
	decimal? RemainingHours,
	decimal ProjectedHours,
	decimal? ProjectedPercent,
	int BusinessDays,
	int BusinessDaysElapsed,
	IReadOnlyList<ServiceWeek> Weeks,
	IReadOnlyList<ServiceRole> Roles,
	IReadOnlyList<ServicePerson> People,
	IReadOnlyList<ServiceProject> Projects);

/// <summary>
/// Client weekly service sheet (the Clouseau one, improved): weekly progress (weeks from Monday cut to the month) with the cumulative against the
/// contract and the expected pace (contracted hours spread over the business days), hours by role, person and project, and the projection of the
/// month: hours / business days elapsed * business days of the month.
/// </summary>
public static class ServiceReportCalculator
{
	public static ServiceSheet Build(DateOnly anyDayOfMonth, decimal? contractedHours, IReadOnlyCollection<ServiceEntry> entries, IReadOnlyCollection<DateOnly> businessDays, DateOnly today)
	{
		var month = ProfitabilityCalculator.MonthStart(anyDayOfMonth);
		var monthEnd = ProfitabilityCalculator.MonthEnd(month);
		var inMonth = entries.Where(e => e.Date >= month && e.Date <= monthEnd).ToList();
		var days = businessDays.Where(d => d >= month && d <= monthEnd).Distinct().OrderBy(d => d).ToList();
		var total = inMonth.Sum(e => e.Hours);
		var elapsed = today < month ? 0 : days.Count(d => d <= today);

		decimal projected;
		if (today >= monthEnd || days.Count == 0)
			projected = total;
		else if (today < month || elapsed == 0)
			projected = total;
		else
			projected = Math.Round(total / elapsed * days.Count, 2, MidpointRounding.AwayFromZero);

		var weeks = new List<ServiceWeek>();
		var cumulative = 0m;
		var weekStart = month.AddDays(-(((int)month.DayOfWeek + 6) % 7));
		for (; weekStart <= monthEnd; weekStart = weekStart.AddDays(7))
		{
			var from = weekStart < month ? month : weekStart;
			var to = weekStart.AddDays(6) > monthEnd ? monthEnd : weekStart.AddDays(6);
			var hours = inMonth.Where(e => e.Date >= from && e.Date <= to).Sum(e => e.Hours);
			cumulative += hours;
			decimal? expected = contractedHours is > 0 && days.Count > 0
				? Math.Round(contractedHours.Value * days.Count(d => d <= to) / days.Count, 2, MidpointRounding.AwayFromZero)
				: null;
			weeks.Add(new ServiceWeek(weekStart, from, to, hours, cumulative, WorkloadCalculator.Percent(cumulative, contractedHours), expected));
		}

		var roles = inMonth.GroupBy(e => e.Role)
			.Select(g => new ServiceRole(g.Key, g.Sum(e => e.Hours), WorkloadCalculator.Percent(g.Sum(e => e.Hours), total) ?? 0m))
			.OrderByDescending(r => r.Hours).ThenBy(r => r.Role, StringComparer.CurrentCulture)
			.ToList();
		var people = inMonth.GroupBy(e => (e.Person, e.Role))
			.Select(g => new ServicePerson(g.Key.Person, g.Key.Role, g.Sum(e => e.Hours)))
			.OrderByDescending(p => p.Hours).ThenBy(p => p.Person, StringComparer.CurrentCulture)
			.ToList();
		var projects = inMonth.GroupBy(e => (e.ProjectCode, e.ProjectName))
			.Select(g => new ServiceProject(g.Key.ProjectCode, g.Key.ProjectName, g.Sum(e => e.Hours)))
			.OrderBy(p => p.Code, StringComparer.Ordinal)
			.ToList();

		return new ServiceSheet(
			month,
			contractedHours,
			total,
			WorkloadCalculator.Percent(total, contractedHours),
			contractedHours is { } c ? c - total : null,
			projected,
			WorkloadCalculator.Percent(projected, contractedHours),
			days.Count,
			elapsed,
			weeks,
			roles,
			people,
			projects);
	}
}
