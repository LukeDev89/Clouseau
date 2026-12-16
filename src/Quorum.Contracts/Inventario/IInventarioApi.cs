using Quorum.Contracts.Comun;
using Refit;

namespace Quorum.Contracts.Inventario;

/// <summary>Inventory API (routes under /api/inventario): assets with their assignments and timeline, software subscriptions and costs.</summary>
[QuorumApi]
public interface IInventarioApi
{
	[Get("/api/inventario/summary")]
	Task<InventorySummaryDto> SummaryAsync(CancellationToken cancellationToken = default);

	[Get("/api/inventario/costs")]
	Task<IReadOnlyList<InventoryMonthlyCostDto>> CostsAsync([Query(Format = "yyyy-MM-dd")] DateOnly from, [Query(Format = "yyyy-MM-dd")] DateOnly to, CancellationToken cancellationToken = default);

	[Get("/api/inventario/mine")]
	Task<MyEquipmentDto> MineAsync(CancellationToken cancellationToken = default);

	[Get("/api/inventario/people/{personId}/equipment")]
	Task<MyEquipmentDto> PersonEquipmentAsync(Guid personId, CancellationToken cancellationToken = default);

	// Assets
	[Get("/api/inventario/assets")]
	Task<PagedResult<AssetListItemDto>> AssetsAsync([Query] AssetQuery query, CancellationToken cancellationToken = default);

	[Get("/api/inventario/assets/{id}")]
	Task<AssetDto> AssetAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/inventario/assets")]
	Task<AssetDto> CreateAssetAsync([Body] SaveAssetRequest request, CancellationToken cancellationToken = default);

	[Put("/api/inventario/assets/{id}")]
	Task<AssetDto> UpdateAssetAsync(Guid id, [Body] SaveAssetRequest request, CancellationToken cancellationToken = default);

	[Delete("/api/inventario/assets/{id}")]
	Task DeleteAssetAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/inventario/assets/{id}/assign")]
	Task<AssetDto> AssignAssetAsync(Guid id, [Body] AssignAssetRequest request, CancellationToken cancellationToken = default);

	[Post("/api/inventario/assets/{id}/return")]
	Task<AssetDto> ReturnAssetAsync(Guid id, [Body] ReturnAssetRequest request, CancellationToken cancellationToken = default);

	[Post("/api/inventario/assets/{id}/status")]
	Task<AssetDto> ChangeAssetStatusAsync(Guid id, [Body] ChangeAssetStatusRequest request, CancellationToken cancellationToken = default);

	[Post("/api/inventario/assets/{id}/notes")]
	Task<AssetDto> AddAssetNoteAsync(Guid id, [Body] AddAssetNoteRequest request, CancellationToken cancellationToken = default);

	// Software subscriptions
	[Get("/api/inventario/subscriptions")]
	Task<PagedResult<SubscriptionListItemDto>> SubscriptionsAsync([Query] SubscriptionQuery query, CancellationToken cancellationToken = default);

	[Get("/api/inventario/subscriptions/{id}")]
	Task<SubscriptionDto> SubscriptionAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/inventario/subscriptions")]
	Task<SubscriptionDto> CreateSubscriptionAsync([Body] SaveSubscriptionRequest request, CancellationToken cancellationToken = default);

	[Put("/api/inventario/subscriptions/{id}")]
	Task<SubscriptionDto> UpdateSubscriptionAsync(Guid id, [Body] SaveSubscriptionRequest request, CancellationToken cancellationToken = default);

	[Delete("/api/inventario/subscriptions/{id}")]
	Task DeleteSubscriptionAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/inventario/subscriptions/{id}/renew")]
	Task<SubscriptionDto> RenewSubscriptionAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/inventario/subscriptions/{id}/seats")]
	Task<SubscriptionDto> AssignSeatAsync(Guid id, [Body] AssignSeatRequest request, CancellationToken cancellationToken = default);

	[Post("/api/inventario/subscriptions/{id}/seats/{seatId}/release")]
	Task<SubscriptionDto> ReleaseSeatAsync(Guid id, Guid seatId, [Body] ReleaseSeatRequest request, CancellationToken cancellationToken = default);
}
