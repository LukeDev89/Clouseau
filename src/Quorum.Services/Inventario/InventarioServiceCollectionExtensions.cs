using Microsoft.Extensions.DependencyInjection;

namespace Quorum.Services.Inventario;

public static class InventarioServiceCollectionExtensions
{
	/// <summary>
	/// Inventory module services (Program.cs already calls it). <see cref="IInventoryCostService"/> is the entry point for the reports
	/// (monthly cost of subscriptions and asset depreciation).
	/// </summary>
	public static IServiceCollection AddQuorumInventario(this IServiceCollection services)
	{
		services.AddScoped<IAssetService, AssetService>();
		services.AddScoped<ISubscriptionService, SubscriptionService>();
		services.AddScoped<IInventoryCostService, InventoryCostService>();
		services.AddScoped<IInventoryOverviewService, InventoryOverviewService>();
		services.AddScoped<ISubscriptionRenewalReminder, SubscriptionRenewalReminder>();
		services.AddHostedService<SubscriptionRenewalWorker>();
		return services;
	}
}
