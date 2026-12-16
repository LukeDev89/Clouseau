using Quorum.Contracts.Inventario;
using Quorum.Model.Inventario;

namespace Quorum.Services.Inventario;

/// <summary>
/// Inventory cost per month for the overhead of the reports: software subscriptions plus straight-line depreciation of the assets, one row per
/// month and currency (without conversion: the caller converts with IConversorMoneda). Months without cost are left out.
/// </summary>
public interface IInventoryCostService
{
	/// <param name="fromMonth">Any day of the first month.</param>
	/// <param name="toMonth">Any day of the last month (inclusive).</param>
	Task<IReadOnlyList<InventoryMonthlyCostDto>> GetMonthlyCostsAsync(DateOnly fromMonth, DateOnly toMonth, CancellationToken cancellationToken = default);
}

public sealed class InventoryCostService(QuorumDbContext db) : IInventoryCostService
{
	public async Task<IReadOnlyList<InventoryMonthlyCostDto>> GetMonthlyCostsAsync(DateOnly fromMonth, DateOnly toMonth, CancellationToken cancellationToken = default)
	{
		if (toMonth < fromMonth)
			(fromMonth, toMonth) = (toMonth, fromMonth);
		var start = InventoryCostCalculator.MonthStart(fromMonth);
		var end = InventoryCostCalculator.MonthEnd(toMonth);
		var subscriptions = await db.Set<SoftwareSubscription>().AsNoTracking()
			.Where(s => s.StartDate <= end && (s.EndDate == null || s.EndDate >= start))
			.Select(s => new SubscriptionCostInput(s.Cost, s.Currency, s.BillingPeriod, s.StartDate, s.EndDate))
			.ToListAsync(cancellationToken);
		var assets = await db.Set<Asset>().AsNoTracking()
			.Where(a => a.PurchaseCost != null && a.PurchaseCost > 0 && a.PurchaseDate != null && a.PurchaseDate <= end)
			.Select(a => new AssetCostInput(a.PurchaseCost, a.Currency, a.PurchaseDate, a.UsefulLifeMonths))
			.ToListAsync(cancellationToken);
		return InventoryCostCalculator.MonthlyCosts(subscriptions, assets, start, end);
	}
}
