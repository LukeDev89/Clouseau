using Quorum.Contracts.Inventario;
using Quorum.Model.Inventario;

namespace Quorum.Services.Inventario;

public static class InventoryMapping
{
	public static AssetKind ToKind(this AssetType type) => (AssetKind)(int)type;
	public static AssetState ToState(this AssetStatus status) => (AssetState)(int)status;
	public static AssetType ToModel(this AssetKind kind) => (AssetType)(int)kind;
	public static AssetStatus ToModel(this AssetState state) => (AssetStatus)(int)state;
	public static BillingPeriod ToModel(this SubscriptionBillingPeriod period) => (BillingPeriod)(int)period;
	public static SubscriptionBillingPeriod ToDto(this BillingPeriod period) => (SubscriptionBillingPeriod)(int)period;
	public static AssetEventType ToDto(this AssetEventKind kind) => (AssetEventType)(int)kind;
}

public static class InventoryAuditActions
{
	public const string AssetDeleted = "inventory.assetDeleted";
	public const string AssetAssigned = "inventory.assetAssigned";
	public const string AssetReturned = "inventory.assetReturned";
	public const string SubscriptionDeleted = "inventory.subscriptionDeleted";
}

public static class InventoryNotificationKinds
{
	public const string AssetAssigned = "inventory.assetAssigned";
	public const string RenewalSoon = "inventory.renewalSoon";
}
