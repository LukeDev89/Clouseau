using Quorum.Contracts.Inventario;
using Quorum.Model.Inventario;

namespace Quorum.Services.Inventario;

/// <summary>Data of a subscription needed for its cost.</summary>
public sealed record SubscriptionCostInput(decimal Cost, string Currency, BillingPeriod BillingPeriod, DateOnly StartDate, DateOnly? EndDate);

/// <summary>Data of an asset needed for its depreciation.</summary>
public sealed record AssetCostInput(decimal? PurchaseCost, string Currency, DateOnly? PurchaseDate, int UsefulLifeMonths);

/// <summary>
/// Inventory cost rules (pure, unit tested). Subscriptions: Monthly = cost every month it is active, Annual = cost / 12 every month it is
/// active, OneTime = the whole cost in the month it starts. Assets: straight-line depreciation of the purchase cost over the useful life,
/// starting the month of purchase; the last month absorbs the rounding so the sum equals the cost.
/// </summary>
public static class InventoryCostCalculator
{
	public static DateOnly MonthStart(DateOnly date) => new(date.Year, date.Month, 1);

	public static DateOnly MonthEnd(DateOnly date) => MonthStart(date).AddMonths(1).AddDays(-1);

	/// <summary>Recurring monthly equivalent (OneTime = 0: it is paid once).</summary>
	public static decimal NominalMonthlyCost(BillingPeriod period, decimal cost) => period switch
	{
		BillingPeriod.Monthly => cost,
		BillingPeriod.Annual => Math.Round(cost / 12m, 2, MidpointRounding.AwayFromZero),
		_ => 0m,
	};

	public static bool IsActiveIn(DateOnly start, DateOnly? end, DateOnly month) =>
		start <= MonthEnd(month) && (end is null || end >= MonthStart(month));

	public static decimal SubscriptionCostInMonth(SubscriptionCostInput s, DateOnly month)
	{
		if (!IsActiveIn(s.StartDate, s.EndDate, month))
			return 0m;
		if (s.BillingPeriod != BillingPeriod.OneTime)
			return NominalMonthlyCost(s.BillingPeriod, s.Cost);
		return MonthStart(s.StartDate) == MonthStart(month) ? s.Cost : 0m;
	}

	public static decimal DepreciationInMonth(AssetCostInput a, DateOnly month)
	{
		if (a.PurchaseCost is not { } cost || cost <= 0 || a.PurchaseDate is not { } purchase || a.UsefulLifeMonths <= 0)
			return 0m;
		var index = MonthsBetween(MonthStart(purchase), MonthStart(month));
		if (index < 0 || index >= a.UsefulLifeMonths)
			return 0m;
		var monthly = Math.Round(cost / a.UsefulLifeMonths, 2, MidpointRounding.AwayFromZero);
		return index == a.UsefulLifeMonths - 1 ? cost - monthly * (a.UsefulLifeMonths - 1) : monthly;
	}

	/// <summary>Purchase cost minus the depreciation up to the month of <paramref name="date"/> (inclusive); null without cost or date.</summary>
	public static decimal? BookValue(AssetCostInput a, DateOnly date)
	{
		if (a.PurchaseCost is not { } cost || a.PurchaseDate is not { } purchase)
			return null;
		if (a.UsefulLifeMonths <= 0)
			return cost;
		var elapsed = Math.Clamp(MonthsBetween(MonthStart(purchase), MonthStart(date)) + 1, 0, a.UsefulLifeMonths);
		var depreciated = 0m;
		for (var i = 0; i < elapsed; i++)
			depreciated += DepreciationInMonth(a, MonthStart(purchase).AddMonths(i));
		return Math.Max(0m, cost - depreciated);
	}

	/// <summary>Cost per month and currency between two months (inclusive); months without cost are left out.</summary>
	public static IReadOnlyList<InventoryMonthlyCostDto> MonthlyCosts(
		IReadOnlyCollection<SubscriptionCostInput> subscriptions, IReadOnlyCollection<AssetCostInput> assets, DateOnly from, DateOnly to)
	{
		var result = new List<InventoryMonthlyCostDto>();
		for (var month = MonthStart(from); month <= MonthStart(to); month = month.AddMonths(1))
		{
			var currencies = subscriptions.Select(s => s.Currency).Concat(assets.Select(a => a.Currency)).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.Ordinal);
			foreach (var currency in currencies)
			{
				var subs = subscriptions.Where(s => string.Equals(s.Currency, currency, StringComparison.OrdinalIgnoreCase)).Sum(s => SubscriptionCostInMonth(s, month));
				var dep = assets.Where(a => string.Equals(a.Currency, currency, StringComparison.OrdinalIgnoreCase)).Sum(a => DepreciationInMonth(a, month));
				if (subs != 0 || dep != 0)
					result.Add(new InventoryMonthlyCostDto(month, currency.ToUpperInvariant(), subs, dep));
			}
		}
		return result;
	}

	public static int MonthsBetween(DateOnly from, DateOnly to) => (to.Year - from.Year) * 12 + to.Month - from.Month;
}

/// <summary>Renewal rules of the subscriptions (pure, unit tested).</summary>
public static class SubscriptionRenewalRules
{
	public static bool IsActive(DateOnly? endDate, DateOnly today) => endDate is null || endDate >= today;

	public static int? DaysToRenewal(DateOnly? renewal, DateOnly today) => renewal is { } r ? r.DayNumber - today.DayNumber : null;

	/// <summary>Active and renewing within <see cref="InventoryRules.RenewalWarningDays"/> days (or overdue).</summary>
	public static bool IsRenewalSoon(DateOnly? renewal, DateOnly? endDate, DateOnly today) =>
		IsActive(endDate, today) && renewal is { } r && r <= today.AddDays(InventoryRules.RenewalWarningDays);

	/// <summary>Next renewal: one month (Monthly) or one year (Annual and OneTime) after the current one.</summary>
	public static DateOnly Next(DateOnly current, BillingPeriod period) => period == BillingPeriod.Monthly ? current.AddMonths(1) : current.AddYears(1);
}
