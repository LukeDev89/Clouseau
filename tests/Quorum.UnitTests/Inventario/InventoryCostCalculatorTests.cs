using Quorum.Contracts.Inventario;
using Quorum.Model.Inventario;
using Quorum.Services.Inventario;

namespace Quorum.UnitTests.Inventario;

public class InventoryCostCalculatorTests
{
	private static DateOnly M(int year, int month) => new(year, month, 1);

	[Fact]
	public void Annual_subscription_costs_a_twelfth_per_month()
	{
		var s = new SubscriptionCostInput(1200m, "USD", BillingPeriod.Annual, new DateOnly(2026, 3, 15), null);
		Assert.Equal(0m, InventoryCostCalculator.SubscriptionCostInMonth(s, M(2026, 2)));
		Assert.Equal(100m, InventoryCostCalculator.SubscriptionCostInMonth(s, M(2026, 3)));
		Assert.Equal(100m, InventoryCostCalculator.SubscriptionCostInMonth(s, M(2027, 8)));
		Assert.Equal(100m, InventoryCostCalculator.NominalMonthlyCost(BillingPeriod.Annual, 1200m));
	}

	[Fact]
	public void Monthly_subscription_stops_after_its_end_date()
	{
		var s = new SubscriptionCostInput(50m, "USD", BillingPeriod.Monthly, M(2026, 1), new DateOnly(2026, 4, 10));
		Assert.Equal(50m, InventoryCostCalculator.SubscriptionCostInMonth(s, M(2026, 4)));
		Assert.Equal(0m, InventoryCostCalculator.SubscriptionCostInMonth(s, M(2026, 5)));
	}

	[Fact]
	public void One_time_payment_counts_only_in_its_month()
	{
		var s = new SubscriptionCostInput(900m, "ARS", BillingPeriod.OneTime, new DateOnly(2026, 6, 20), null);
		Assert.Equal(900m, InventoryCostCalculator.SubscriptionCostInMonth(s, M(2026, 6)));
		Assert.Equal(0m, InventoryCostCalculator.SubscriptionCostInMonth(s, M(2026, 7)));
		Assert.Equal(0m, InventoryCostCalculator.NominalMonthlyCost(BillingPeriod.OneTime, 900m));
	}

	[Fact]
	public void Straight_line_depreciation_and_last_month_absorbs_rounding()
	{
		var a = new AssetCostInput(1000m, "USD", new DateOnly(2026, 1, 20), 3);
		Assert.Equal(0m, InventoryCostCalculator.DepreciationInMonth(a, M(2025, 12)));
		Assert.Equal(333.33m, InventoryCostCalculator.DepreciationInMonth(a, M(2026, 1)));
		Assert.Equal(333.33m, InventoryCostCalculator.DepreciationInMonth(a, M(2026, 2)));
		Assert.Equal(333.34m, InventoryCostCalculator.DepreciationInMonth(a, M(2026, 3)));
		Assert.Equal(0m, InventoryCostCalculator.DepreciationInMonth(a, M(2026, 4)));
	}

	[Fact]
	public void Book_value_goes_down_to_zero()
	{
		var a = new AssetCostInput(1200m, "USD", new DateOnly(2026, 1, 5), 12);
		Assert.Equal(1100m, InventoryCostCalculator.BookValue(a, new DateOnly(2026, 1, 31)));
		Assert.Equal(600m, InventoryCostCalculator.BookValue(a, new DateOnly(2026, 6, 1)));
		Assert.Equal(0m, InventoryCostCalculator.BookValue(a, new DateOnly(2028, 1, 1)));
		Assert.Equal(1200m, InventoryCostCalculator.BookValue(a, new DateOnly(2025, 12, 1)));
		Assert.Null(InventoryCostCalculator.BookValue(a with { PurchaseCost = null }, new DateOnly(2026, 6, 1)));
	}

	[Fact]
	public void Asset_without_cost_or_date_does_not_depreciate()
	{
		Assert.Equal(0m, InventoryCostCalculator.DepreciationInMonth(new AssetCostInput(null, "USD", M(2026, 1), 36), M(2026, 1)));
		Assert.Equal(0m, InventoryCostCalculator.DepreciationInMonth(new AssetCostInput(100m, "USD", null, 36), M(2026, 1)));
	}

	[Fact]
	public void Monthly_costs_group_by_currency_and_skip_empty_months()
	{
		var subs = new[]
		{
			new SubscriptionCostInput(120m, "USD", BillingPeriod.Annual, M(2026, 2), null),
			new SubscriptionCostInput(5000m, "ARS", BillingPeriod.Monthly, M(2026, 3), null),
		};
		var assets = new[] { new AssetCostInput(360m, "usd", M(2026, 2), 36) };

		var rows = InventoryCostCalculator.MonthlyCosts(subs, assets, M(2026, 1), M(2026, 3));

		Assert.Equal(
			[
				new InventoryMonthlyCostDto(M(2026, 2), "USD", 10m, 10m),
				new InventoryMonthlyCostDto(M(2026, 3), "ARS", 5000m, 0m),
				new InventoryMonthlyCostDto(M(2026, 3), "USD", 10m, 10m),
			],
			rows);
		Assert.Equal(20m, rows[0].Total);
	}

	[Fact]
	public void Renewal_warning_within_thirty_days_or_overdue_while_active()
	{
		var today = new DateOnly(2026, 5, 1);
		Assert.True(SubscriptionRenewalRules.IsRenewalSoon(today.AddDays(30), null, today));
		Assert.False(SubscriptionRenewalRules.IsRenewalSoon(today.AddDays(31), null, today));
		Assert.True(SubscriptionRenewalRules.IsRenewalSoon(today.AddDays(-3), null, today));
		Assert.False(SubscriptionRenewalRules.IsRenewalSoon(today.AddDays(5), today.AddDays(-1), today));
		Assert.False(SubscriptionRenewalRules.IsRenewalSoon(null, null, today));
		Assert.Equal(-3, SubscriptionRenewalRules.DaysToRenewal(today.AddDays(-3), today));
	}

	[Fact]
	public void Next_renewal_by_period()
	{
		var current = new DateOnly(2026, 1, 31);
		Assert.Equal(new DateOnly(2026, 2, 28), SubscriptionRenewalRules.Next(current, BillingPeriod.Monthly));
		Assert.Equal(new DateOnly(2027, 1, 31), SubscriptionRenewalRules.Next(current, BillingPeriod.Annual));
	}
}
