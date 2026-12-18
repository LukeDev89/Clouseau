namespace Quorum.Contracts.Errors;

public static partial class ErrorCodes
{
	/// <summary>Boards module (connections, links, sync, activity types, internal tasks).</summary>
	public static class Boards
	{
		public const string ConnectionNameTaken = "boards.connectionNameTaken";
		public const string TokenRequired = "boards.tokenRequired";
		public const string TokenUnreadable = "boards.tokenUnreadable";
		public const string InvalidBaseUrl = "boards.invalidBaseUrl";
		public const string AuthenticationFailed = "boards.authenticationFailed";
		public const string RemoteNotFound = "boards.remoteNotFound";
		public const string Unreachable = "boards.unreachable";
		public const string RemoteError = "boards.remoteError";
		public const string SyncInProgress = "boards.syncInProgress";
		public const string SyncInterrupted = "boards.syncInterrupted";
		public const string ConnectionInactive = "boards.connectionInactive";
		public const string LinkDuplicated = "boards.linkDuplicated";
		public const string ActivityTypeNameTaken = "boards.activityTypeNameTaken";
		public const string ActivityTypeInUse = "boards.activityTypeInUse";
		public const string NotInternalTask = "boards.notInternalTask";
		public const string TaskHasHours = "boards.taskHasHours";
		public const string TeamRequired = "boards.teamRequired";
	}
}
