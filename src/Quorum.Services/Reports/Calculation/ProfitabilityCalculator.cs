using Quorum.Model.Clients;
using Quorum.Model.People;
using Quorum.Model.Settings;

namespace Quorum.Services.Reports.Calculation;

/// <summary>Sale rate of a contract (null role or seniority = any).</summary>
public sealed record RateFact(Guid? JobRoleId, Guid? SeniorityId, decimal HourlyRate);

/// <summary>Time entry reduced to what the reports need.</summary>
public sealed record EntryFact(Guid ProjectId, Guid PersonId, DateOnly Date, decimal Hours, bool IsBillable);

public sealed record ProjectFact(Guid Id, Guid? ContractId, bool IsBillable);

public sealed record ContractFact(
	Guid Id,
	BillingMode Mode,
	string Currency,
	DateOnly Start,
	DateOnly? End,
	decimal? FixedAmount,
	decimal? MonthlyFee,
	IReadOnlyList<RateFact> Rates);

public sealed record AssignmentFact(Guid ProjectId, Guid PersonId, DateOnly From, DateOnly? To, Guid? JobRoleId, decimal? BillRateOverride);

public sealed record PersonFact(Guid Id, Guid JobRoleId, Guid? SeniorityId);

/// <summary>Monthly operating cost: <see cref="ProjectId"/> null = general (spread by hours).</summary>
public sealed record OverheadFact(DateOnly Month, Guid? ProjectId, decimal Amount, string Currency);

/// <summary>Work item estimate for fixed-price progress: Done items with their closing date.</summary>
public sealed record ProgressFact(Guid ProjectId, decimal Estimate, bool Done, DateOnly? ClosedOn);

/// <summary>Everything the profitability engine needs for a range of whole months (loaded once from the database).</summary>
public sealed class ProfitabilityInput
{
	public required string ReportingCurrency { get; init; }

	/// <summary>First month (any day: it is normalized).</summary>
	public required DateOnly FromMonth { get; init; }

	/// <summary>Last month (any day: it is normalized).</summary>
	public required DateOnly ToMonth { get; init; }

	/// <summary>All the entries of the months, of every project (the general overhead is spread over the total hours).</summary>
	public IReadOnlyList<EntryFact> Entries { get; init; } = [];

	/// <summary>Projects with entries, contract or overhead in the range (contract projects are needed to split fixed revenue).</summary>
	public IReadOnlyList<ProjectFact> Projects { get; init; } = [];
	public IReadOnlyList<ContractFact> Contracts { get; init; } = [];
	public IReadOnlyList<AssignmentFact> Assignments { get; init; } = [];
	public IReadOnlyList<PersonFact> People { get; init; } = [];
	public IReadOnlyDictionary<Guid, IReadOnlyList<PersonCostRate>> CostRates { get; init; } = new Dictionary<Guid, IReadOnlyList<PersonCostRate>>();
	public IReadOnlyCollection<CurrencyRate> CurrencyRates { get; init; } = [];
	public IReadOnlyList<OverheadFact> Overheads { get; init; } = [];
	public IReadOnlyList<ProgressFact> Progress { get; init; } = [];
}

/// <summary>Figures of one project in one month, in the reporting currency.</summary>
public sealed record ProjectMonthFigures(
	Guid ProjectId,
	DateOnly Month,
	decimal Hours,
	decimal BillableHours,
	decimal Revenue,
	decimal HourCost,
	decimal DirectOverhead,
	decimal GeneralOverhead)
{
	public decimal TotalCost => HourCost + DirectOverhead + GeneralOverhead;
	public decimal Margin => Revenue - TotalCost;
	public decimal? MarginPercent => RagCalculator.MarginPercent(Revenue, TotalCost);
}

/// <summary>Cost of the hours of one person in one project and month.</summary>
public sealed record PersonCostFigures(Guid PersonId, Guid ProjectId, DateOnly Month, decimal Hours, decimal Cost, bool MissingCost);

public sealed class ProfitabilityResult
{
	public List<ProjectMonthFigures> Projects { get; } = [];
	public List<PersonCostFigures> PersonCosts { get; } = [];
	public HashSet<Guid> PeopleWithoutCost { get; } = [];
	public HashSet<string> MissingCurrencies { get; } = new(StringComparer.Ordinal);
}

/// <summary>
/// Pure profitability formulas (docs/ESPECIFICACION.md, Fórmulas):
/// <list type="bullet">
/// <item>Entry cost = hours * hourly cost in force on the date, converted to the reporting currency with the rate of the day (or the last one before).</item>
/// <item>T&amp;M revenue = billable hours * rate: assignment BillRateOverride &gt; ContractRate (role, seniority) &gt; ContractRate (role) &gt; 0.</item>
/// <item>FixedPrice: FixedAmount spread by month of validity (contract with end date) or by progress (Done estimate closed in the month over the
/// total estimate). Retainer: MonthlyFee per month of validity. Fixed revenue is split among the contract projects by hours of the month.</item>
/// <item>Margin = revenue - (hour cost + project overhead + general overhead spread by hours).</item>
/// </list>
/// </summary>
public static class ProfitabilityCalculator
{
	public static DateOnly MonthStart(DateOnly date) => new(date.Year, date.Month, 1);

	public static DateOnly MonthEnd(DateOnly date) => MonthStart(date).AddMonths(1).AddDays(-1);

	/// <summary>First day of every month between both dates (inclusive).</summary>
	public static IReadOnlyList<DateOnly> Months(DateOnly from, DateOnly to)
	{
		var months = new List<DateOnly>();
		for (var m = MonthStart(from); m <= MonthStart(to); m = m.AddMonths(1))
			months.Add(m);
		return months;
	}

	/// <summary>Sale rate of an hour: override of the assignment &gt; exact (role, seniority) rate &gt; role rate (no seniority) &gt; 0.</summary>
	public static decimal ResolveBillRate(decimal? assignmentOverride, Guid? jobRoleId, Guid? seniorityId, IEnumerable<RateFact> rates)
	{
		if (assignmentOverride is { } rate)
			return rate;
		if (jobRoleId is null)
			return 0m;
		var list = rates as IReadOnlyCollection<RateFact> ?? rates.ToList();
		if (seniorityId is not null && list.FirstOrDefault(r => r.JobRoleId == jobRoleId && r.SeniorityId == seniorityId) is { } exact)
			return exact.HourlyRate;
		return list.FirstOrDefault(r => r.JobRoleId == jobRoleId && r.SeniorityId is null)?.HourlyRate ?? 0m;
	}

	/// <summary>Assignment of the person to the project in force on the date (the most recent one if they overlap).</summary>
	public static AssignmentFact? AssignmentOn(IEnumerable<AssignmentFact> assignments, Guid projectId, Guid personId, DateOnly date) =>
		assignments
			.Where(a => a.ProjectId == projectId && a.PersonId == personId && a.From <= date && (a.To is null || a.To >= date))
			.OrderByDescending(a => a.From)
			.FirstOrDefault();

	/// <summary>Number of months touched by the validity (inclusive).</summary>
	public static int MonthsOfValidity(DateOnly start, DateOnly end) =>
		end < start ? 0 : (end.Year - start.Year) * 12 + end.Month - start.Month + 1;

	/// <summary>The month overlaps the validity of the contract.</summary>
	public static bool InValidity(DateOnly month, DateOnly start, DateOnly? end) =>
		MonthStart(start) <= MonthStart(month) && (end is null || MonthStart(end.Value) >= MonthStart(month));

	/// <summary>FixedPrice revenue spread by month of validity: FixedAmount / months of validity in each month of the validity.</summary>
	public static decimal FixedPriceByMonth(decimal fixedAmount, DateOnly start, DateOnly end, DateOnly month)
	{
		var months = MonthsOfValidity(start, end);
		return months == 0 || !InValidity(month, start, end) ? 0m : fixedAmount / months;
	}

	/// <summary>FixedPrice revenue by progress: FixedAmount * Done estimate closed in the month / total estimate.</summary>
	public static decimal FixedPriceByProgress(decimal fixedAmount, decimal doneEstimateInMonth, decimal totalEstimate) =>
		totalEstimate <= 0 ? 0m : fixedAmount * doneEstimateInMonth / totalEstimate;

	/// <summary>Retainer revenue: the monthly fee in each month of validity.</summary>
	public static decimal Retainer(decimal monthlyFee, DateOnly start, DateOnly? end, DateOnly month) =>
		InValidity(month, start, end) ? monthlyFee : 0m;

	/// <summary>Share of the general overhead: amount * project hours / total hours of the month (0 without hours).</summary>
	public static decimal GeneralOverheadShare(decimal generalOverhead, decimal projectHours, decimal totalHours) =>
		totalHours <= 0 ? 0m : generalOverhead * projectHours / totalHours;

	/// <summary>Computes the figures of every project and month of the input.</summary>
	public static ProfitabilityResult Compute(ProfitabilityInput input)
	{
		var result = new ProfitabilityResult();
		var reporting = input.ReportingCurrency;
		var projects = input.Projects.ToDictionary(p => p.Id);
		var contracts = input.Contracts.ToDictionary(c => c.Id);
		var people = input.People.ToDictionary(p => p.Id);
		var contractProjects = input.Projects.Where(p => p.ContractId is not null && p.IsBillable)
			.GroupBy(p => p.ContractId!.Value).ToDictionary(g => g.Key, g => g.Select(p => p.Id).ToList());

		decimal Convert(decimal amount, string currency, DateOnly date)
		{
			if (amount == 0)
				return 0m;
			if (CurrencyConversion.Rate(input.CurrencyRates, currency, reporting, date) is { } rate)
				return amount * rate;
			result.MissingCurrencies.Add(currency.Trim().ToUpperInvariant());
			return 0m;
		}

		foreach (var month in Months(input.FromMonth, input.ToMonth))
		{
			var monthEnd = MonthEnd(month);
			var entries = input.Entries.Where(e => e.Date >= month && e.Date <= monthEnd).ToList();
			var totalHours = entries.Sum(e => e.Hours);
			var hoursByProject = entries.GroupBy(e => e.ProjectId).ToDictionary(g => g.Key, g => g.Sum(e => e.Hours));

			var hours = new Dictionary<Guid, decimal>();
			var billable = new Dictionary<Guid, decimal>();
			var revenue = new Dictionary<Guid, decimal>();
			var hourCost = new Dictionary<Guid, decimal>();
			var direct = new Dictionary<Guid, decimal>();
			var general = new Dictionary<Guid, decimal>();

			// Hours: cost and T&M revenue entry by entry.
			var personCosts = new Dictionary<(Guid Person, Guid Project), (decimal Hours, decimal Cost, bool Missing)>();
			foreach (var e in entries)
			{
				Add(hours, e.ProjectId, e.Hours);
				if (e.IsBillable)
					Add(billable, e.ProjectId, e.Hours);

				var cost = 0m;
				var missing = false;
				if (input.CostRates.TryGetValue(e.PersonId, out var rates) && HourlyCostCalculation.CurrentCost(e.PersonId, rates, e.Date) is { } current)
					cost = Convert(e.Hours * current.HourlyCost, current.Currency, e.Date);
				else
				{
					missing = true;
					result.PeopleWithoutCost.Add(e.PersonId);
				}
				Add(hourCost, e.ProjectId, cost);
				var key = (e.PersonId, e.ProjectId);
				var previous = personCosts.GetValueOrDefault(key);
				personCosts[key] = (previous.Hours + e.Hours, previous.Cost + cost, previous.Missing || missing);

				if (!e.IsBillable || !projects.TryGetValue(e.ProjectId, out var project) || !project.IsBillable
					|| project.ContractId is not { } contractId || !contracts.TryGetValue(contractId, out var contract)
					|| contract.Mode != BillingMode.TimeAndMaterials)
					continue;
				var assignment = AssignmentOn(input.Assignments, e.ProjectId, e.PersonId, e.Date);
				var person = people.GetValueOrDefault(e.PersonId);
				var rate = ResolveBillRate(assignment?.BillRateOverride, assignment?.JobRoleId ?? person?.JobRoleId, person?.SeniorityId, contract.Rates);
				Add(revenue, e.ProjectId, Convert(e.Hours * rate, contract.Currency, e.Date));
			}

			// Fixed price and retainer: contract revenue of the month split among its projects by hours.
			foreach (var contract in input.Contracts.Where(c => c.Mode != BillingMode.TimeAndMaterials))
			{
				if (!contractProjects.TryGetValue(contract.Id, out var projectIds) || projectIds.Count == 0)
					continue;
				var amount = contract.Mode switch
				{
					BillingMode.Retainer => Retainer(contract.MonthlyFee ?? 0m, contract.Start, contract.End, month),
					BillingMode.FixedPrice when contract.End is { } end => FixedPriceByMonth(contract.FixedAmount ?? 0m, contract.Start, end, month),
					BillingMode.FixedPrice => FixedPriceByProgress(
						contract.FixedAmount ?? 0m,
						input.Progress.Where(p => projectIds.Contains(p.ProjectId) && p.Done && p.ClosedOn >= month && p.ClosedOn <= monthEnd).Sum(p => p.Estimate),
						input.Progress.Where(p => projectIds.Contains(p.ProjectId)).Sum(p => p.Estimate)),
					_ => 0m,
				};
				if (amount == 0)
					continue;
				var converted = Convert(amount, contract.Currency, month);
				var contractHours = projectIds.Sum(id => hoursByProject.GetValueOrDefault(id));
				foreach (var projectId in projectIds)
				{
					var share = contractHours > 0 ? hoursByProject.GetValueOrDefault(projectId) / contractHours : 1m / projectIds.Count;
					Add(revenue, projectId, converted * share);
				}
			}

			// Operating costs: direct to the project, general spread by hours.
			foreach (var overhead in input.Overheads.Where(o => MonthStart(o.Month) == month))
			{
				var amount = Convert(overhead.Amount, overhead.Currency, month);
				if (overhead.ProjectId is { } projectId)
					Add(direct, projectId, amount);
				else
					foreach (var (projectId2, projectHours) in hoursByProject)
						Add(general, projectId2, GeneralOverheadShare(amount, projectHours, totalHours));
			}

			var ids = hours.Keys.Concat(revenue.Keys).Concat(direct.Keys).Concat(general.Keys).Distinct();
			foreach (var id in ids)
			{
				result.Projects.Add(new ProjectMonthFigures(
					id,
					month,
					hours.GetValueOrDefault(id),
					billable.GetValueOrDefault(id),
					Round(revenue.GetValueOrDefault(id)),
					Round(hourCost.GetValueOrDefault(id)),
					Round(direct.GetValueOrDefault(id)),
					Round(general.GetValueOrDefault(id))));
			}
			foreach (var ((personId, projectId), value) in personCosts)
				result.PersonCosts.Add(new PersonCostFigures(personId, projectId, month, value.Hours, Round(value.Cost), value.Missing));
		}
		return result;
	}

	public static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

	private static void Add(Dictionary<Guid, decimal> map, Guid key, decimal value) => map[key] = map.GetValueOrDefault(key) + value;
}
