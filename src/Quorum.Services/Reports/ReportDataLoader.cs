using Quorum.Model.Clients;
using Quorum.Model.TimeTracking;
using Quorum.Model.People;
using Quorum.Model.Projects;
using Quorum.Model.Reports;
using Quorum.Model.Settings;
using Quorum.Model.Boards;
using Quorum.Services.Inventory;
using Quorum.Services.Reports.Calculation;

namespace Quorum.Services.Reports;

/// <summary>Loads from the database the facts the pure calculators need (no business rules here).</summary>
public interface IReportDataLoader
{
	Task<CompanyProfile> CompanyAsync(CancellationToken cancellationToken = default);

	/// <summary>Input of <see cref="ProfitabilityCalculator.Compute"/> for whole months between both dates.</summary>
	Task<ProfitabilityInput> ProfitabilityInputAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken = default);
}

public sealed class ReportDataLoader(QuorumDbContext db, IHourlyCost hourlyCost, IInventoryCostService inventoryCosts) : IReportDataLoader
{
	private CompanyProfile? _company;

	public async Task<CompanyProfile> CompanyAsync(CancellationToken cancellationToken = default) =>
		_company ??= await db.Set<CompanyProfile>().AsNoTracking().FirstOrDefaultAsync(cancellationToken) ?? new CompanyProfile();

	public async Task<ProfitabilityInput> ProfitabilityInputAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken = default)
	{
		var company = await CompanyAsync(cancellationToken);
		var start = ProfitabilityCalculator.MonthStart(from);
		var end = ProfitabilityCalculator.MonthEnd(to);

		var entries = await db.Set<TimeEntry>().AsNoTracking()
			.Where(e => e.Date >= start && e.Date <= end)
			.Select(e => new EntryFact(e.ProjectId, e.PersonId, e.Date, e.Hours, e.IsBillable))
			.ToListAsync(cancellationToken);
		var overheads = await db.Set<OverheadCost>().AsNoTracking()
			.Where(o => o.Month >= start && o.Month <= end)
			.Select(o => new OverheadFact(o.Month, o.ProjectId, o.Amount, o.Currency))
			.ToListAsync(cancellationToken);
		// Inventory (software subscriptions and asset depreciation) is a general operating cost, spread by hours; the calculator converts its
		// currency to the reporting one like any other overhead.
		overheads.AddRange((await inventoryCosts.GetMonthlyCostsAsync(start, end, cancellationToken))
			.Where(c => c.Total != 0)
			.Select(c => new OverheadFact(c.Month, null, c.Total, c.Currency)));

		var contracts = await db.Set<Contract>().AsNoTracking()
			.Where(c => c.StartDate <= end && (c.EndDate == null || c.EndDate >= start) || c.BillingMode == BillingMode.FixedPrice)
			.Select(c => new
			{
				c.Id, c.BillingMode, c.Currency, c.StartDate, c.EndDate, c.FixedAmount, c.MonthlyFee,
				Rates = c.Rates.Select(r => new RateFact(r.JobRoleId, r.SeniorityId, r.HourlyRate)).ToList(),
			})
			.ToListAsync(cancellationToken);
		var contractIds = contracts.Select(c => c.Id).ToList();

		var projectIds = entries.Select(e => e.ProjectId).Concat(overheads.Where(o => o.ProjectId != null).Select(o => o.ProjectId!.Value)).Distinct().ToList();
		var projects = await db.Set<Project>().AsNoTracking()
			.Where(p => projectIds.Contains(p.Id) || (p.ContractId != null && contractIds.Contains(p.ContractId.Value)))
			.Select(p => new ProjectFact(p.Id, p.ContractId, p.IsBillable && !p.IsInternal))
			.ToListAsync(cancellationToken);
		var allProjectIds = projects.Select(p => p.Id).ToList();

		var personIds = entries.Select(e => e.PersonId).Distinct().ToList();
		var people = await db.Set<Person>().AsNoTracking()
			.Where(p => personIds.Contains(p.Id))
			.Select(p => new PersonFact(p.Id, p.JobRoleId, p.SeniorityId))
			.ToListAsync(cancellationToken);
		var assignments = await db.Set<ProjectAssignment>().AsNoTracking()
			.Where(a => allProjectIds.Contains(a.ProjectId) && personIds.Contains(a.PersonId))
			.Select(a => new AssignmentFact(a.ProjectId, a.PersonId, a.From, a.To, a.JobRoleId, a.BillRateOverride))
			.ToListAsync(cancellationToken);

		// Progress only for fixed-price contracts without end date (revenue by progress).
		var byProgress = contracts.Where(c => c.BillingMode == BillingMode.FixedPrice && c.EndDate == null).Select(c => c.Id).ToList();
		var progressProjects = projects.Where(p => p.ContractId is { } c && byProgress.Contains(c)).Select(p => p.Id).ToList();
		var progress = progressProjects.Count == 0
			? []
			: (await db.Set<WorkItem>().AsNoTracking()
				.Where(w => progressProjects.Contains(w.ProjectId) && w.IsActive && w.OriginalEstimateHours != null)
				.Select(w => new { w.ProjectId, w.OriginalEstimateHours, w.StateCategory, w.ClosedAt })
				.ToListAsync(cancellationToken))
				.Select(w => new ProgressFact(w.ProjectId, w.OriginalEstimateHours ?? 0m, w.StateCategory == StateCategory.Done,
					w.ClosedAt is { } c ? DateOnly.FromDateTime(c.UtcDateTime) : null))
				.ToList();

		var currencies = contracts.Select(c => c.Currency).Concat(overheads.Select(o => o.Currency)).ToHashSet(StringComparer.Ordinal);
		var costRates = await hourlyCost.RatesAsync(personIds, cancellationToken);
		foreach (var rate in costRates.Values.SelectMany(r => r))
			currencies.Add(rate.Currency);
		currencies.Add(company.ReportingCurrency);
		currencies.Add(CurrencyConversion.PivotCurrency);
		var currencyRates = await db.Set<CurrencyRate>().AsNoTracking()
			.Where(r => r.Date <= end && currencies.Contains(r.FromCurrency) && currencies.Contains(r.ToCurrency))
			.ToListAsync(cancellationToken);

		return new ProfitabilityInput
		{
			ReportingCurrency = company.ReportingCurrency,
			FromMonth = start,
			ToMonth = end,
			Entries = entries,
			Projects = projects,
			Contracts = contracts.Select(c => new ContractFact(c.Id, c.BillingMode, c.Currency, c.StartDate, c.EndDate, c.FixedAmount, c.MonthlyFee, c.Rates)).ToList(),
			Assignments = assignments,
			People = people,
			CostRates = costRates,
			CurrencyRates = currencyRates,
			Overheads = overheads,
			Progress = progress,
		};
	}
}
