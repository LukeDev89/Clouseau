namespace Quorum.Contracts.Errores;

public static partial class ErrorCodes
{
	public static class Inventory
	{
		public const string DuplicateCode = "inventory.duplicateCode";
		public const string AssetNotAvailable = "inventory.assetNotAvailable";
		public const string AssetNotAssigned = "inventory.assetNotAssigned";
		public const string InvalidStatus = "inventory.invalidStatus";
		public const string AssetHasHistory = "inventory.assetHasHistory";
		public const string NoSeatsAvailable = "inventory.noSeatsAvailable";
		public const string SeatAlreadyAssigned = "inventory.seatAlreadyAssigned";
		public const string SeatsBelowUsage = "inventory.seatsBelowUsage";
		public const string SubscriptionEnded = "inventory.subscriptionEnded";
		public const string NoRenewalDate = "inventory.noRenewalDate";
		public const string InvalidDate = "inventory.invalidDate";
		public const string PersonInactive = "inventory.personInactive";
		public const string SubscriptionHasHistory = "inventory.subscriptionHasHistory";
	}
}
