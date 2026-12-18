using Quorum.Model.People;
using Quorum.Services.Common;

namespace Quorum.UnitTests.Common;

public class HourlyCostTests
{
	[Fact]
	public void Default_monthly_hours_are_workday_times_21()
	{
		Assert.Equal(168m, HourlyCostCalculation.DefaultMonthlyHours(8m));
		Assert.Equal(126m, HourlyCostCalculation.DefaultMonthlyHours(6m));
	}

	[Fact]
	public void Hourly_cost_rounds_to_four_decimals()
	{
		Assert.Equal(5952.3810m, HourlyCostCalculation.HourlyCost(1_000_000m, 168m));
		Assert.Equal(0m, HourlyCostCalculation.HourlyCost(1_000_000m, 0m));
	}

	[Fact]
	public void Current_rate_is_the_latest_not_after_the_date()
	{
		var person = Guid.NewGuid();
		var rates = new[]
		{
			new PersonCostRate { PersonId = person, ValidFrom = new DateOnly(2026, 1, 1), MonthlyCost = 1_000_000m, MonthlyHours = 160m },
			new PersonCostRate { PersonId = person, ValidFrom = new DateOnly(2026, 4, 1), MonthlyCost = 1_200_000m, MonthlyHours = 160m },
			new PersonCostRate { PersonId = person, ValidFrom = new DateOnly(2026, 9, 1), MonthlyCost = 1_500_000m, MonthlyHours = 160m },
		};
		Assert.Null(HourlyCostCalculation.Current(rates, new DateOnly(2025, 12, 31)));
		Assert.Equal(1_000_000m, HourlyCostCalculation.Current(rates, new DateOnly(2026, 3, 31))!.MonthlyCost);
		Assert.Equal(1_200_000m, HourlyCostCalculation.Current(rates, new DateOnly(2026, 4, 1))!.MonthlyCost);

		var current = HourlyCostCalculation.CurrentCost(person, rates, new DateOnly(2026, 10, 1))!;
		Assert.Equal(9375m, current.HourlyCost);
		Assert.Equal(new DateOnly(2026, 9, 1), current.EffectiveFrom);
	}

	[Fact]
	public void Complete_computes_monthly_hours_and_hourly_cost()
	{
		var rate = new PersonCostRate { MonthlyCost = 840_000m };
		HourlyCostCalculation.Complete(rate, 8m);
		Assert.Equal(168m, rate.MonthlyHours);
		Assert.Equal(5000m, rate.HourlyCost);

		var withHours = new PersonCostRate { MonthlyCost = 800_000m, MonthlyHours = 100m };
		HourlyCostCalculation.Complete(withHours, 8m);
		Assert.Equal(100m, withHours.MonthlyHours);
		Assert.Equal(8000m, withHours.HourlyCost);
	}
}
