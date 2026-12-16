using Quorum.Contracts.Comun;
using Quorum.Contracts.Errores;
using Quorum.Contracts.Reportes;
using Quorum.Contracts.Seguridad;
using Quorum.Model.Clientes;
using Quorum.Model.Horas;
using Quorum.Model.Personas;
using Quorum.Model.Proyectos;
using Quorum.Model.Reportes;
using Quorum.Model.Tableros;
using Quorum.Services.Reportes.Calculation;

namespace Quorum.Services.Reportes;

/// <summary>Hours, occupancy, overtime, contract consumption, costs and profitability reports (queries over the pure calculators).</summary>
public interface IReportsService
{
	Task<ReportFiltersDto> FiltersAsync(CancellationToken cancellationToken = default);
	Task<ReportsOverviewDto> OverviewAsync(CancellationToken cancellationToken = default);
	Task<HoursReportDto> HoursAsync(ReportQuery query, CancellationToken cancellationToken = default);
	Task<OccupancyReportDto> OccupancyAsync(ReportQuery query, CancellationToken cancellationToken = default);
	Task<OvertimeReportDto> OvertimeAsync(ReportQuery query, CancellationToken cancellationToken = default);
	Task<ContractConsumptionReportDto> ContractConsumptionAsync(ReportQuery query, CancellationToken cancellationToken = default);
	Task<CostReportDto> CostsAsync(ReportQuery query, CancellationToken cancellationToken = default);
	Task<ProfitabilityReportDto> ProfitabilityAsync(ReportQuery query, CancellationToken cancellationToken = default);
}

public sealed class ReportsService(
	QuorumDbContext db,
	ICurrentUser currentUser,
	IReportAccessService accessService,
	IReportDataLoader loader,
	ICalendarioLaboral calendar,
	TimeProvider clock) : IReportsService
{
	/// <summary>Longest range of a report (months).</summary>
	public const int MaxMonths = 36;

	public static class GroupByOptions
	{
		public const string Project = "Project";
		public const string Person = "Person";
		public const string Activity = "Activity";
		public const string ProjectPerson = "ProjectPerson";
		public const string PersonActivity = "PersonActivity";
		public const string Client = "Client";
	}

	private DateOnly Today => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

	public async Task<ReportFiltersDto> FiltersAsync(CancellationToken cancellationToken = default)
	{
		var access = await accessService.GetAsync(cancellationToken);
		var company = await loader.CompanyAsync(cancellationToken);
		var projects = await access.Projects(db.Set<Project>().AsNoTracking())
			.OrderBy(p => p.Code)
			.Select(p => new { p.Id, p.Code, p.Name, p.ClientId, ClientName = p.Client != null ? p.Client.Name : null, p.ManagerPersonId, p.ContractId })
			.ToListAsync(cancellationToken);

		List<LookupItem> clients;
		List<LookupItem> managers;
		List<LookupItem> contracts;
		if (access.Full)
		{
			clients = await db.Set<Client>().AsNoTracking().OrderBy(c => c.Name).Select(c => new LookupItem(c.Id, c.Name, null)).ToListAsync(cancellationToken);
			contracts = await db.Set<Contract>().AsNoTracking().OrderBy(c => c.Client.Name).ThenBy(c => c.Name)
				.Select(c => new LookupItem(c.Id, c.Name, c.Client.Name)).ToListAsync(cancellationToken);
		}
		else
		{
			var clientIds = projects.Where(p => p.ClientId != null).Select(p => p.ClientId!.Value).Distinct().ToList();
			var contractIds = projects.Where(p => p.ContractId != null).Select(p => p.ContractId!.Value).Distinct().ToList();
			clients = await db.Set<Client>().AsNoTracking().Where(c => clientIds.Contains(c.Id)).OrderBy(c => c.Name)
				.Select(c => new LookupItem(c.Id, c.Name, null)).ToListAsync(cancellationToken);
			contracts = await db.Set<Contract>().AsNoTracking().Where(c => contractIds.Contains(c.Id)).OrderBy(c => c.Client.Name).ThenBy(c => c.Name)
				.Select(c => new LookupItem(c.Id, c.Name, c.Client.Name)).ToListAsync(cancellationToken);
		}
		var managerIds = projects.Where(p => p.ManagerPersonId != null).Select(p => p.ManagerPersonId!.Value).Distinct().ToList();
		managers = await db.Set<Person>().AsNoTracking().Where(p => managerIds.Contains(p.Id)).OrderBy(p => p.LastName).ThenBy(p => p.FirstName)
			.Select(p => new LookupItem(p.Id, p.FirstName + " " + p.LastName, null)).ToListAsync(cancellationToken);
		var activities = await db.Set<ActivityType>().AsNoTracking().OrderBy(a => a.Name)
			.Select(a => new LookupItem(a.Id, a.Name, null)).ToListAsync(cancellationToken);

		return new ReportFiltersDto(
			clients,
			managers,
			projects.Select(p => new LookupItem(p.Id, p.Code + " · " + p.Name, p.ClientName)).ToList(),
			activities,
			contracts,
			company.ReportingCurrency);
	}

	public async Task<ReportsOverviewDto> OverviewAsync(CancellationToken cancellationToken = default)
	{
		var company = await loader.CompanyAsync(cancellationToken);
		var month = ProfitabilityCalculator.MonthStart(Today);
		var query = new ReportQuery { From = month, To = ProfitabilityCalculator.MonthEnd(month) };

		int? green = null, amber = null, red = null, none = null;
		if (currentUser.HasPermission(QuorumPermissions.Rag.Ver))
		{
			var ragAccess = await accessService.GetForRagAsync(cancellationToken);
			var latest = await ragAccess.Projects(db.Set<Project>().AsNoTracking())
				.Where(p => p.Status != ProjectStatus.Closed)
				.Select(p => db.Set<RagReport>().Where(r => r.ProjectId == p.Id).OrderByDescending(r => r.WeekStart).Select(r => (RagStatus?)r.OverallStatus).FirstOrDefault())
				.ToListAsync(cancellationToken);
			green = latest.Count(s => s == RagStatus.Green);
			amber = latest.Count(s => s == RagStatus.Amber);
			red = latest.Count(s => s == RagStatus.Red);
			none = latest.Count(s => s == null);
		}

		decimal? hours = null, billable = null, occupancy = null;
		if (currentUser.HasPermission(QuorumPermissions.Reportes.Horas))
		{
			var occ = await OccupancyAsync(query, cancellationToken);
			hours = occ.Rows.Sum(r => r.Hours);
			billable = occ.BillableHours;
			occupancy = occ.OccupancyPercent;
		}

		decimal? revenue = null, margin = null, marginPercent = null;
		if (currentUser.HasPermission(QuorumPermissions.Reportes.Rentabilidad))
		{
			var profit = await ProfitabilityAsync(query, cancellationToken);
			revenue = profit.Total.Revenue;
			margin = profit.Total.Margin;
			marginPercent = profit.Total.MarginPercent;
		}
		return new ReportsOverviewDto(month, green, amber, red, none, hours, billable, occupancy, revenue, margin, marginPercent, company.ReportingCurrency);
	}

	public async Task<HoursReportDto> HoursAsync(ReportQuery query, CancellationToken cancellationToken = default)
	{
		ValidateRange(query.From, query.To);
		var access = await accessService.GetAsync(cancellationToken);
		var entries = await FilteredEntries(access, query)
			.Select(e => new
			{
				e.ProjectId, ProjectName = e.Project.Code + " · " + e.Project.Name,
				e.PersonId, PersonName = e.Person.FirstName + " " + e.Person.LastName,
				e.ActivityTypeId, ActivityName = e.ActivityType != null ? e.ActivityType.Name : null,
				e.Hours, e.IsBillable,
			})
			.ToListAsync(cancellationToken);

		var groupBy = query.GroupBy switch
		{
			GroupByOptions.Person or GroupByOptions.Activity or GroupByOptions.ProjectPerson or GroupByOptions.PersonActivity => query.GroupBy,
			_ => GroupByOptions.Project,
		};
		var total = entries.Sum(e => e.Hours);
		const string noActivity = "-";
		var rows = entries
			.GroupBy(e => groupBy switch
			{
				GroupByOptions.Person => (Id: (Guid?)e.PersonId, Label: e.PersonName, SecId: (Guid?)null, Sec: (string?)null),
				GroupByOptions.Activity => (e.ActivityTypeId, e.ActivityName ?? noActivity, null, null),
				GroupByOptions.ProjectPerson => (e.ProjectId, e.ProjectName, e.PersonId, e.PersonName),
				GroupByOptions.PersonActivity => (e.PersonId, e.PersonName, e.ActivityTypeId, e.ActivityName ?? noActivity),
				_ => (e.ProjectId, e.ProjectName, null, null),
			})
			.Select(g => new HoursRowDto(g.Key.Id, g.Key.Label, g.Key.SecId, g.Key.Sec, g.Sum(e => e.Hours), g.Where(e => e.IsBillable).Sum(e => e.Hours),
				WorkloadCalculator.Percent(g.Sum(e => e.Hours), total) ?? 0m))
			.OrderBy(r => r.Label, StringComparer.CurrentCulture).ThenByDescending(r => r.Hours)
			.ToList();
		return new HoursReportDto(groupBy, rows, total, entries.Where(e => e.IsBillable).Sum(e => e.Hours));
	}

	public async Task<OccupancyReportDto> OccupancyAsync(ReportQuery query, CancellationToken cancellationToken = default)
	{
		var (from, to) = WholeMonths(query);
		var access = await accessService.GetAsync(cancellationToken);
		var people = await PeopleInScope(access, query.PersonId, from, to, cancellationToken);
		var ids = people.Select(p => p.Id).ToList();
		var calendars = await calendar.ObtenerAsync(ids, from, to, cancellationToken);
		var entries = await db.Set<TimeEntry>().AsNoTracking()
			.Where(e => ids.Contains(e.PersonId) && e.Date >= from && e.Date <= to)
			.Select(e => new { e.PersonId, e.Date, e.Hours, e.IsBillable })
			.ToListAsync(cancellationToken);
		var months = ProfitabilityCalculator.Months(from, to);
		var rows = new List<OccupancyRowDto>();
		foreach (var person in people)
		{
			foreach (var month in months)
			{
				var end = ProfitabilityCalculator.MonthEnd(month);
				var capacity = calendars.TryGetValue(person.Id, out var cal)
					? cal.Dias.Where(d => d.Fecha >= month && d.Fecha <= end).Sum(d => d.HorasEsperadas)
					: 0m;
				var own = entries.Where(e => e.PersonId == person.Id && e.Date >= month && e.Date <= end).ToList();
				var billableHours = own.Where(e => e.IsBillable).Sum(e => e.Hours);
				if (capacity == 0 && own.Count == 0)
					continue;
				rows.Add(new OccupancyRowDto(person.Id, person.Name, month, capacity, own.Sum(e => e.Hours), billableHours,
					WorkloadCalculator.OccupancyPercent(billableHours, capacity)));
			}
		}
		var totalCapacity = rows.Sum(r => r.CapacityHours);
		var totalBillable = rows.Sum(r => r.BillableHours);
		return new OccupancyReportDto(months, rows, totalCapacity, totalBillable, WorkloadCalculator.OccupancyPercent(totalBillable, totalCapacity));
	}

	public async Task<OvertimeReportDto> OvertimeAsync(ReportQuery query, CancellationToken cancellationToken = default)
	{
		ValidateRange(query.From, query.To);
		var access = await accessService.GetAsync(cancellationToken);
		var people = await PeopleInScope(access, query.PersonId, query.From, query.To, cancellationToken);
		var ids = people.Select(p => p.Id).ToList();
		var calendars = await calendar.ObtenerAsync(ids, query.From, query.To, cancellationToken);
		var hours = (await db.Set<TimeEntry>().AsNoTracking()
				.Where(e => ids.Contains(e.PersonId) && e.Date >= query.From && e.Date <= query.To)
				.GroupBy(e => new { e.PersonId, e.Date })
				.Select(g => new { g.Key.PersonId, g.Key.Date, Hours = g.Sum(e => e.Hours) })
				.ToListAsync(cancellationToken))
			.GroupBy(e => e.PersonId)
			.ToDictionary(g => g.Key, g => (IReadOnlyDictionary<DateOnly, decimal>)g.ToDictionary(e => e.Date, e => e.Hours));

		var rows = new List<OvertimeRowDto>();
		foreach (var person in people)
		{
			if (!calendars.TryGetValue(person.Id, out var cal) || !hours.TryGetValue(person.Id, out var byDay))
				continue;
			var summary = WorkloadCalculator.Overtime(cal.Dias, byDay);
			if (summary.Total <= 0)
				continue;
			rows.Add(new OvertimeRowDto(person.Id, person.Name, summary.WorkingDayExcess, summary.NonWorkingDayHours, summary.Total,
				summary.Days.Select(d => new OvertimeDayDto(d.Date, d.DayType.ToString(), d.ExpectedHours, d.Hours, d.OvertimeHours)).ToList()));
		}
		rows = rows.OrderByDescending(r => r.TotalOvertime).ThenBy(r => r.PersonName, StringComparer.CurrentCulture).ToList();
		return new OvertimeReportDto(rows, rows.Sum(r => r.TotalOvertime));
	}

	public async Task<ContractConsumptionReportDto> ContractConsumptionAsync(ReportQuery query, CancellationToken cancellationToken = default)
	{
		var month = ProfitabilityCalculator.MonthStart(query.From == default ? Today : query.From);
		var end = ProfitabilityCalculator.MonthEnd(month);
		var access = await accessService.GetAsync(cancellationToken);
		var factor = await db.Set<RagFactor>().AsNoTracking().FirstOrDefaultAsync(f => f.MetricCode == RagMetric.ContractConsumption && f.IsActive, cancellationToken);

		var contracts = access.Contracts(db.Set<Contract>().AsNoTracking(), db.Set<Project>())
			.Where(c => c.StartDate <= end && (c.EndDate == null || c.EndDate >= month));
		if (query.ClientId is { } clientId)
			contracts = contracts.Where(c => c.ClientId == clientId);
		if (query.ContractId is { } contractId)
			contracts = contracts.Where(c => c.Id == contractId);
		var list = await contracts
			.OrderBy(c => c.Client.Name).ThenBy(c => c.Name)
			.Select(c => new { c.Id, c.Name, Client = c.Client.Name, c.BillingMode, c.MonthlyHours, c.TotalHours, c.StartDate })
			.ToListAsync(cancellationToken);
		var ids = list.Select(c => c.Id).ToList();
		var hours = await db.Set<TimeEntry>().AsNoTracking()
			.Where(e => e.IsBillable && e.Project.ContractId != null && ids.Contains(e.Project.ContractId.Value) && e.Date <= end)
			.GroupBy(e => new { ContractId = e.Project.ContractId!.Value, InMonth = e.Date >= month })
			.Select(g => new { g.Key.ContractId, g.Key.InMonth, Hours = g.Sum(e => e.Hours) })
			.ToListAsync(cancellationToken);

		var reference = Today < month ? month : Today;
		if (reference > end)
			reference = end;
		var elapsed = RagCalculator.MonthElapsedFraction(reference);
		var rows = list.Select(c =>
		{
			var monthHours = hours.Where(h => h.ContractId == c.Id && h.InMonth).Sum(h => h.Hours);
			var accumulated = hours.Where(h => h.ContractId == c.Id).Sum(h => h.Hours);
			var deviation = RagCalculator.ContractConsumption(monthHours, c.MonthlyHours, elapsed);
			var status = deviation is { } d ? RagCalculator.Evaluate(RagMetric.ContractConsumption, d, factor?.AmberThreshold, factor?.RedThreshold).ToString() : null;
			return new ContractConsumptionRowDto(c.Id, c.Name, c.Client, c.BillingMode.ToString(), month, c.MonthlyHours, monthHours,
				WorkloadCalculator.Percent(monthHours, c.MonthlyHours), Math.Round(elapsed * 100m, 2), deviation, status, c.TotalHours, accumulated);
		}).ToList();
		return new ContractConsumptionReportDto(month, rows);
	}

	public async Task<CostReportDto> CostsAsync(ReportQuery query, CancellationToken cancellationToken = default)
	{
		var (from, to) = WholeMonths(query);
		var access = await accessService.GetAsync(cancellationToken);
		var input = await loader.ProfitabilityInputAsync(from, to, cancellationToken);
		var result = ProfitabilityCalculator.Compute(input);
		var visibleProjects = await VisibleProjectIdsAsync(access, query, cancellationToken);

		var costs = result.PersonCosts.Where(c => visibleProjects.Contains(c.ProjectId) && access.CanSeePerson(c.PersonId)
			&& (query.PersonId is null || c.PersonId == query.PersonId)).ToList();
		var names = await NamesAsync(costs.Select(c => c.PersonId), costs.Select(c => c.ProjectId), cancellationToken);
		var rows = costs.GroupBy(c => (c.PersonId, c.ProjectId))
			.Select(g =>
			{
				var h = g.Sum(c => c.Hours);
				var cost = g.Sum(c => c.Cost);
				var missing = g.Any(c => c.MissingCost);
				return new CostRowDto(g.Key.PersonId, names.People.GetValueOrDefault(g.Key.PersonId, "?"), g.Key.ProjectId, names.Projects.GetValueOrDefault(g.Key.ProjectId, "?"),
					h, h > 0 && !missing ? Math.Round(cost / h, 2) : null, cost, missing);
			})
			.OrderBy(r => r.PersonName, StringComparer.CurrentCulture).ThenBy(r => r.ProjectName, StringComparer.CurrentCulture)
			.ToList();
		var projectFigures = result.Projects.Where(p => visibleProjects.Contains(p.ProjectId)).ToList();
		var withoutCost = rows.Where(r => r.MissingCost).Select(r => r.PersonName).Distinct().OrderBy(n => n, StringComparer.CurrentCulture).ToList();
		return new CostReportDto(input.ReportingCurrency, rows, rows.Sum(r => r.Hours), rows.Sum(r => r.Cost),
			projectFigures.Sum(p => p.DirectOverhead), projectFigures.Sum(p => p.GeneralOverhead), withoutCost, result.MissingCurrencies.Order().ToList());
	}

	public async Task<ProfitabilityReportDto> ProfitabilityAsync(ReportQuery query, CancellationToken cancellationToken = default)
	{
		var (from, to) = WholeMonths(query);
		var access = await accessService.GetAsync(cancellationToken);
		var input = await loader.ProfitabilityInputAsync(from, to, cancellationToken);
		var result = ProfitabilityCalculator.Compute(input);
		var visibleProjects = await VisibleProjectIdsAsync(access, query, cancellationToken);
		var figures = result.Projects.Where(p => visibleProjects.Contains(p.ProjectId)).ToList();

		var projectInfo = await db.Set<Project>().AsNoTracking()
			.Where(p => visibleProjects.Contains(p.Id))
			.Select(p => new { p.Id, Label = p.Code + " · " + p.Name, p.ClientId, ClientName = p.Client != null ? p.Client.Name : null })
			.ToDictionaryAsync(p => p.Id, cancellationToken);
		var byClient = query.GroupBy == GroupByOptions.Client;
		var months = ProfitabilityCalculator.Months(from, to);

		var rows = figures
			.GroupBy(f => byClient ? projectInfo.GetValueOrDefault(f.ProjectId)?.ClientId ?? Guid.Empty : f.ProjectId)
			.Select(g =>
			{
				var info = projectInfo.GetValueOrDefault(g.First().ProjectId);
				var name = byClient ? info?.ClientName ?? "-" : info?.Label ?? "?";
				var secondary = byClient ? null : info?.ClientName;
				var monthly = months.Select(m => Sum(m, g.Where(f => f.Month == m))).ToList();
				var total = Sum(from, g);
				return new ProfitabilityRowDto(g.Key, name, secondary, total.Hours, total.Revenue, total.HourCost, total.DirectOverhead, total.GeneralOverhead,
					total.TotalCost, total.Margin, total.MarginPercent, monthly);
			})
			.OrderBy(r => r.Name, StringComparer.CurrentCulture)
			.ToList();

		var withoutCost = await db.Set<Person>().AsNoTracking()
			.Where(p => result.PeopleWithoutCost.Contains(p.Id))
			.OrderBy(p => p.LastName).Select(p => p.FirstName + " " + p.LastName)
			.ToListAsync(cancellationToken);
		return new ProfitabilityReportDto(
			input.ReportingCurrency,
			byClient ? GroupByOptions.Client : GroupByOptions.Project,
			rows,
			months.Select(m => Sum(m, figures.Where(f => f.Month == m))).ToList(),
			Sum(from, figures),
			withoutCost,
			result.MissingCurrencies.Order().ToList());
	}

	/// <summary>Adds up the figures of several project-months.</summary>
	internal static ProfitabilityMonthDto Sum(DateOnly month, IEnumerable<ProjectMonthFigures> figures)
	{
		var list = figures.ToList();
		var revenue = list.Sum(f => f.Revenue);
		var cost = list.Sum(f => f.TotalCost);
		return new ProfitabilityMonthDto(month, list.Sum(f => f.Hours), revenue, list.Sum(f => f.HourCost), list.Sum(f => f.DirectOverhead),
			list.Sum(f => f.GeneralOverhead), cost, revenue - cost, RagCalculator.MarginPercent(revenue, cost));
	}

	internal static void ValidateRange(DateOnly from, DateOnly to)
	{
		if (from == default || to == default || to < from || ProfitabilityCalculator.Months(from, to).Count > MaxMonths)
			throw new ValidationRuleException($"Invalid range: from must not be after to and the range cannot exceed {MaxMonths} months.", ErrorCodes.Reports.InvalidRange, MaxMonths);
	}

	private static (DateOnly From, DateOnly To) WholeMonths(ReportQuery query)
	{
		ValidateRange(query.From, query.To);
		return (ProfitabilityCalculator.MonthStart(query.From), ProfitabilityCalculator.MonthEnd(query.To));
	}

	private IQueryable<TimeEntry> FilteredEntries(ReportAccess access, ReportQuery query)
	{
		var entries = access.Entries(db.Set<TimeEntry>().AsNoTracking()).Where(e => e.Date >= query.From && e.Date <= query.To);
		if (query.ProjectId is { } projectId)
			entries = entries.Where(e => e.ProjectId == projectId);
		if (query.PersonId is { } personId)
			entries = entries.Where(e => e.PersonId == personId);
		if (query.ActivityTypeId is { } activityId)
			entries = entries.Where(e => e.ActivityTypeId == activityId);
		if (query.ClientId is { } clientId)
			entries = entries.Where(e => e.Project.ClientId == clientId);
		if (query.ContractId is { } contractId)
			entries = entries.Where(e => e.Project.ContractId == contractId);
		return entries;
	}

	private async Task<HashSet<Guid>> VisibleProjectIdsAsync(ReportAccess access, ReportQuery query, CancellationToken cancellationToken)
	{
		var projects = access.Projects(db.Set<Project>().AsNoTracking());
		if (query.ProjectId is { } projectId)
			projects = projects.Where(p => p.Id == projectId);
		if (query.ClientId is { } clientId)
			projects = projects.Where(p => p.ClientId == clientId);
		if (query.ContractId is { } contractId)
			projects = projects.Where(p => p.ContractId == contractId);
		return (await projects.Select(p => p.Id).ToListAsync(cancellationToken)).ToHashSet();
	}

	private sealed record PersonRow(Guid Id, string Name);

	/// <summary>Active people (in the range) the user can see, optionally one.</summary>
	private async Task<List<PersonRow>> PeopleInScope(ReportAccess access, Guid? personId, DateOnly from, DateOnly to, CancellationToken cancellationToken)
	{
		var people = db.Set<Person>().AsNoTracking().Where(p => p.HireDate <= to && (p.TerminationDate == null || p.TerminationDate >= from));
		if (!access.Full)
			people = access.People.Filter(people, p => p.Id);
		if (personId is { } id)
			people = people.Where(p => p.Id == id);
		return await people.OrderBy(p => p.LastName).ThenBy(p => p.FirstName)
			.Select(p => new PersonRow(p.Id, p.FirstName + " " + p.LastName))
			.ToListAsync(cancellationToken);
	}

	private async Task<(Dictionary<Guid, string> People, Dictionary<Guid, string> Projects)> NamesAsync(IEnumerable<Guid> personIds, IEnumerable<Guid> projectIds, CancellationToken cancellationToken)
	{
		var people = personIds.Distinct().ToList();
		var projects = projectIds.Distinct().ToList();
		return (
			await db.Set<Person>().AsNoTracking().Where(p => people.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.FirstName + " " + p.LastName, cancellationToken),
			await db.Set<Project>().AsNoTracking().Where(p => projects.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.Code + " · " + p.Name, cancellationToken));
	}
}
