using Quorum.Model.Clientes;
using Quorum.Model.Personas;
using Quorum.Model.Sistema;
using Quorum.Services.Reportes.Calculation;

namespace Quorum.UnitTests.Reportes;

public class ProfitabilityCalculatorTests
{
	private static readonly Guid Dev = Guid.NewGuid();
	private static readonly Guid Senior = Guid.NewGuid();
	private static readonly Guid Junior = Guid.NewGuid();
	private static readonly DateOnly December = new(2026, 12, 1);

	private static readonly RateFact[] Rates =
	[
		new(Dev, Senior, 50m),
		new(Dev, null, 40m),
	];

	[Fact]
	public void Assignment_override_wins_over_every_contract_rate()
	{
		Assert.Equal(70m, ProfitabilityCalculator.ResolveBillRate(70m, Dev, Senior, Rates));
	}

	[Fact]
	public void Rate_by_role_and_seniority_wins_over_rate_by_role()
	{
		Assert.Equal(50m, ProfitabilityCalculator.ResolveBillRate(null, Dev, Senior, Rates));
		Assert.Equal(40m, ProfitabilityCalculator.ResolveBillRate(null, Dev, Junior, Rates));
		Assert.Equal(40m, ProfitabilityCalculator.ResolveBillRate(null, Dev, null, Rates));
	}

	[Fact]
	public void Without_matching_rate_the_sale_is_zero()
	{
		Assert.Equal(0m, ProfitabilityCalculator.ResolveBillRate(null, Guid.NewGuid(), Senior, Rates));
		Assert.Equal(0m, ProfitabilityCalculator.ResolveBillRate(null, null, Senior, Rates));
	}

	[Fact]
	public void Fixed_price_with_end_date_is_spread_by_month_of_validity()
	{
		var start = new DateOnly(2026, 1, 10);
		var end = new DateOnly(2026, 12, 20);
		Assert.Equal(12, ProfitabilityCalculator.MonthsOfValidity(start, end));
		Assert.Equal(100_000m, ProfitabilityCalculator.FixedPriceByMonth(1_200_000m, start, end, new DateOnly(2026, 1, 1)));
		Assert.Equal(100_000m, ProfitabilityCalculator.FixedPriceByMonth(1_200_000m, start, end, December));
		Assert.Equal(0m, ProfitabilityCalculator.FixedPriceByMonth(1_200_000m, start, end, new DateOnly(2027, 1, 1)));
	}

	[Fact]
	public void Fixed_price_without_end_date_is_earned_by_progress()
	{
		// 30 of 120 estimated hours closed in the month: a quarter of the amount.
		Assert.Equal(225_000m, ProfitabilityCalculator.FixedPriceByProgress(900_000m, 30m, 120m));
		Assert.Equal(0m, ProfitabilityCalculator.FixedPriceByProgress(900_000m, 30m, 0m));
	}

	[Fact]
	public void Retainer_is_the_monthly_fee_in_each_month_of_validity()
	{
		var start = new DateOnly(2026, 11, 15);
		Assert.Equal(100_000m, ProfitabilityCalculator.Retainer(100_000m, start, null, new DateOnly(2026, 11, 1)));
		Assert.Equal(100_000m, ProfitabilityCalculator.Retainer(100_000m, start, null, December));
		Assert.Equal(0m, ProfitabilityCalculator.Retainer(100_000m, start, null, new DateOnly(2026, 10, 1)));
		Assert.Equal(0m, ProfitabilityCalculator.Retainer(100_000m, start, new DateOnly(2026, 11, 30), December));
	}

	[Fact]
	public void General_overhead_is_spread_by_hours()
	{
		Assert.Equal(25_500m, ProfitabilityCalculator.GeneralOverheadShare(30_000m, 17m, 20m));
		Assert.Equal(0m, ProfitabilityCalculator.GeneralOverheadShare(30_000m, 17m, 0m));
	}

	/// <summary>
	/// Worked example (December 2026, reporting currency ARS, USD at 1000):
	/// project A (T&amp;M in USD): P1 senior 10 h billable at 50 USD, P2 junior 5 h billable at 40 USD (role rate) and 2 h not billable;
	/// project B (internal): P1 3 h. P1 costs 800,000 / 160 = 5,000 per hour, P2 480,000 / 160 = 3,000.
	/// Operating costs: 10,000 direct to A and 30,000 general (A has 17 of the 20 hours).
	/// A: sale 700,000; hour cost 71,000; direct 10,000; general 25,500; margin 593,500 (84.79 %).
	/// B: no sale; hour cost 15,000; general 4,500; margin -19,500.
	/// </summary>
	[Fact]
	public void Worked_example_of_margin_by_project()
	{
		var p1 = Guid.NewGuid();
		var p2 = Guid.NewGuid();
		var a = Guid.NewGuid();
		var b = Guid.NewGuid();
		var contract = Guid.NewGuid();
		var input = new ProfitabilityInput
		{
			ReportingCurrency = "ARS",
			FromMonth = December,
			ToMonth = December,
			Entries =
			[
				new(a, p1, new DateOnly(2026, 12, 2), 10m, true),
				new(a, p2, new DateOnly(2026, 12, 3), 5m, true),
				new(a, p2, new DateOnly(2026, 12, 3), 2m, false),
				new(b, p1, new DateOnly(2026, 12, 4), 3m, false),
			],
			Projects = [new(a, contract, true), new(b, null, false)],
			Contracts = [new(contract, BillingMode.TimeAndMaterials, "USD", new DateOnly(2026, 1, 1), null, null, null, Rates)],
			People = [new(p1, Dev, Senior), new(p2, Dev, Junior)],
			CostRates = new Dictionary<Guid, IReadOnlyList<PersonCostRate>>
			{
				[p1] = [new PersonCostRate { PersonId = p1, ValidFrom = new DateOnly(2026, 1, 1), MonthlyCost = 800_000m, MonthlyHours = 160m, Currency = "ARS" }],
				[p2] = [new PersonCostRate { PersonId = p2, ValidFrom = new DateOnly(2026, 1, 1), MonthlyCost = 480_000m, MonthlyHours = 160m, Currency = "ARS" }],
			},
			CurrencyRates = [new CurrencyRate { Date = December, FromCurrency = "USD", ToCurrency = "ARS", Rate = 1000m }],
			Overheads = [new(December, a, 10_000m, "ARS"), new(December, null, 30_000m, "ARS")],
		};

		var result = ProfitabilityCalculator.Compute(input);

		var projectA = Assert.Single(result.Projects, p => p.ProjectId == a);
		Assert.Equal(17m, projectA.Hours);
		Assert.Equal(15m, projectA.BillableHours);
		Assert.Equal(700_000m, projectA.Revenue);
		Assert.Equal(71_000m, projectA.HourCost);
		Assert.Equal(10_000m, projectA.DirectOverhead);
		Assert.Equal(25_500m, projectA.GeneralOverhead);
		Assert.Equal(106_500m, projectA.TotalCost);
		Assert.Equal(593_500m, projectA.Margin);
		Assert.Equal(84.79m, projectA.MarginPercent);

		var projectB = Assert.Single(result.Projects, p => p.ProjectId == b);
		Assert.Equal(0m, projectB.Revenue);
		Assert.Equal(19_500m, projectB.TotalCost);
		Assert.Equal(-19_500m, projectB.Margin);
		Assert.Null(projectB.MarginPercent);

		var p1InA = Assert.Single(result.PersonCosts, c => c.PersonId == p1 && c.ProjectId == a);
		Assert.Equal(50_000m, p1InA.Cost);
		Assert.Empty(result.PeopleWithoutCost);
		Assert.Empty(result.MissingCurrencies);
	}

	[Fact]
	public void Retainer_revenue_is_split_among_contract_projects_by_hours()
	{
		var person = Guid.NewGuid();
		var x = Guid.NewGuid();
		var y = Guid.NewGuid();
		var contract = Guid.NewGuid();
		var input = new ProfitabilityInput
		{
			ReportingCurrency = "ARS",
			FromMonth = December,
			ToMonth = December,
			Entries = [new(x, person, new DateOnly(2026, 12, 2), 6m, true), new(y, person, new DateOnly(2026, 12, 3), 2m, true)],
			Projects = [new(x, contract, true), new(y, contract, true)],
			Contracts = [new(contract, BillingMode.Retainer, "ARS", new DateOnly(2026, 11, 15), null, null, 100_000m, [])],
		};

		var result = ProfitabilityCalculator.Compute(input);

		Assert.Equal(75_000m, result.Projects.Single(p => p.ProjectId == x).Revenue);
		Assert.Equal(25_000m, result.Projects.Single(p => p.ProjectId == y).Revenue);
		// Nobody has a cost loaded: it is reported.
		Assert.Contains(person, result.PeopleWithoutCost);
	}

	[Fact]
	public void Without_hours_the_fixed_revenue_is_split_evenly()
	{
		var x = Guid.NewGuid();
		var y = Guid.NewGuid();
		var contract = Guid.NewGuid();
		var input = new ProfitabilityInput
		{
			ReportingCurrency = "ARS",
			FromMonth = December,
			ToMonth = December,
			Projects = [new(x, contract, true), new(y, contract, true)],
			Contracts = [new(contract, BillingMode.FixedPrice, "ARS", new DateOnly(2026, 11, 1), new DateOnly(2027, 2, 28), 400_000m, null, [])],
		};

		var result = ProfitabilityCalculator.Compute(input);

		Assert.All(result.Projects, p => Assert.Equal(50_000m, p.Revenue));
	}

	[Fact]
	public void Missing_exchange_rate_is_reported_and_counts_zero()
	{
		var x = Guid.NewGuid();
		var contract = Guid.NewGuid();
		var input = new ProfitabilityInput
		{
			ReportingCurrency = "ARS",
			FromMonth = December,
			ToMonth = December,
			Projects = [new(x, contract, true)],
			Contracts = [new(contract, BillingMode.Retainer, "USD", new DateOnly(2026, 1, 1), null, null, 1000m, [])],
		};

		var result = ProfitabilityCalculator.Compute(input);

		Assert.Contains("USD", result.MissingCurrencies);
		Assert.Equal(0m, result.Projects.Single().Revenue);
	}

	[Fact]
	public void Months_lists_the_first_day_of_each_month()
	{
		var months = ProfitabilityCalculator.Months(new DateOnly(2026, 11, 20), new DateOnly(2027, 1, 5));
		Assert.Equal([new DateOnly(2026, 11, 1), December, new DateOnly(2027, 1, 1)], months);
	}
}
