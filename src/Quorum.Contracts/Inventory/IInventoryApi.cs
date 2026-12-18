using Quorum.Contracts.Common;
using Refit;

namespace Quorum.Contracts.Inventory;

/// <summary>Inventory API (routes under /api/inventory): assets with their assignments and timeline, software subscriptions and costs.</summary>
[QuorumApi]
public interface IInventoryApi
{
	[Get("/api/inventory/summary")]
	Task<InventorySummaryDto> SummaryAsync(CancellationToken cancellationToken = default);

	[Get("/api/inventory/costs")]
	Task<IReadOnlyList<InventoryMonthlyCostDto>> CostsAsync([Query(Format = "yyyy-MM-dd")] DateOnly from, [Query(Format = "yyyy-MM-dd")] DateOnly to, CancellationToken cancellationToken = default);

	[Get("/api/inventory/mine")]
	Task<MyEquipmentDto> MineAsync(CancellationToken cancellationToken = default);

	[Get("/api/inventory/people/{personId}/equipment")]
	Task<MyEquipmentDto> PersonEquipmentAsync(Guid personId, CancellationToken cancellationToken = default);

	// Assets
	[Get("/api/inventory/assets")]
	Task<PagedResult<AssetListItemDto>> AssetsAsync([Query] AssetQuery query, CancellationToken cancellationToken = default);

	[Get("/api/inventory/assets/{id}")]
	Task<AssetDto> AssetAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/inventory/assets")]
	Task<AssetDto> CreateAssetAsync([Body] SaveAssetRequest request, CancellationToken cancellationToken = default);

	[Put("/api/inventory/assets/{id}")]
	Task<AssetDto> UpdateAssetAsync(Guid id, [Body] SaveAssetRequest request, CancellationToken cancellationToken = default);

	[Delete("/api/inventory/assets/{id}")]
	Task DeleteAssetAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/inventory/assets/{id}/assign")]
	Task<AssetDto> AssignAssetAsync(Guid id, [Body] AssignAssetRequest request, CancellationToken cancellationToken = default);

	[Post("/api/inventory/assets/{id}/return")]
	Task<AssetDto> ReturnAssetAsync(Guid id, [Body] ReturnAssetRequest request, CancellationToken cancellationToken = default);

	[Post("/api/inventory/assets/{id}/status")]
	Task<AssetDto> ChangeAssetStatusAsync(Guid id, [Body] ChangeAssetStatusRequest request, CancellationToken cancellationToken = default);

	[Post("/api/inventory/assets/{id}/notes")]
	Task<AssetDto> AddAssetNoteAsync(Guid id, [Body] AddAssetNoteRequest request, CancellationToken cancellationToken = default);

	// Software subscriptions
	[Get("/api/inventory/subscriptions")]
	Task<PagedResult<SubscriptionListItemDto>> SubscriptionsAsync([Query] SubscriptionQuery query, CancellationToken cancellationToken = default);

	[Get("/api/inventory/subscriptions/{id}")]
	Task<SubscriptionDto> SubscriptionAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/inventory/subscriptions")]
	Task<SubscriptionDto> CreateSubscriptionAsync([Body] SaveSubscriptionRequest request, CancellationToken cancellationToken = default);

	[Put("/api/inventory/subscriptions/{id}")]
	Task<SubscriptionDto> UpdateSubscriptionAsync(Guid id, [Body] SaveSubscriptionRequest request, CancellationToken cancellationToken = default);

	[Delete("/api/inventory/subscriptions/{id}")]
	Task DeleteSubscriptionAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/inventory/subscriptions/{id}/renew")]
	Task<SubscriptionDto> RenewSubscriptionAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/inventory/subscriptions/{id}/seats")]
	Task<SubscriptionDto> AssignSeatAsync(Guid id, [Body] AssignSeatRequest request, CancellationToken cancellationToken = default);

	[Post("/api/inventory/subscriptions/{id}/seats/{seatId}/release")]
	Task<SubscriptionDto> ReleaseSeatAsync(Guid id, Guid seatId, [Body] ReleaseSeatRequest request, CancellationToken cancellationToken = default);
}
