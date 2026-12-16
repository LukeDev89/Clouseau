using Quorum.Model.Boards;
using Quorum.Contracts.Errors;

namespace Quorum.Services.Boards.Providers;

/// <summary>
/// Connector to an external board (one implementation per <see cref="BoardProvider"/>). Implementations use named clients of
/// IHttpClientFactory and put the credentials on each request (never on shared default headers). Tokens never reach logs or exceptions.
/// </summary>
public interface IBoardProvider
{
	BoardProvider Provider { get; }

	/// <summary>Checks the credentials and returns the account name and how many projects it sees.</summary>
	Task<BoardTestResult> TestConnectionAsync(BoardCredentials credentials, CancellationToken cancellationToken = default);

	/// <summary>Projects visible to the credentials.</summary>
	Task<IReadOnlyList<RemoteProject>> GetProjectsAsync(BoardCredentials credentials, CancellationToken cancellationToken = default);

	/// <summary>Work items of the linked project (scope: open plus closed in the last ImportClosedDays) changed since <paramref name="changedSince"/>.</summary>
	Task<IReadOnlyList<RemoteWorkItem>> GetWorkItemsAsync(BoardCredentials credentials, BoardLinkScope link, DateTimeOffset? changedSince, CancellationToken cancellationToken = default);

	/// <summary>Ids of every item currently in the scope of the link (to detect items that disappeared or left the scope).</summary>
	Task<IReadOnlySet<string>> GetScopeIdsAsync(BoardCredentials credentials, BoardLinkScope link, CancellationToken cancellationToken = default);

	/// <summary>Publishes (or updates) the hours of a time entry on the external item.</summary>
	Task<WorklogPushResult> PushWorklogAsync(BoardCredentials credentials, WorklogPush push, CancellationToken cancellationToken = default);

	/// <summary>Withdraws what was published for a time entry.</summary>
	Task RemoveWorklogAsync(BoardCredentials credentials, WorklogRemoval removal, CancellationToken cancellationToken = default);
}

/// <summary>Decrypted credentials of a connection (only in memory, never logged).</summary>
public sealed record BoardCredentials(BoardProvider Provider, string BaseUrl, string? UserEmail, string Token, string? SprintField = null, string? StoryPointsField = null)
{
	/// <summary>Hides the token if someone logs the record.</summary>
	public override string ToString() => $"{Provider} {BaseUrl}";
}

/// <summary>What a project link imports.</summary>
public sealed record BoardLinkScope(string ExternalProjectId, string? ExternalProjectName, string? Filter, int ImportClosedDays);

public sealed record BoardTestResult(string? AccountName, int ProjectCount);

public sealed record RemoteProject(string Id, string Name, string? Key);

/// <summary>Work item as read from the board, already normalized.</summary>
public sealed record RemoteWorkItem
{
	public required string ExternalId { get; init; }
	public string? ExternalKey { get; init; }
	public string? Url { get; init; }
	public required string Title { get; init; }
	public string? Type { get; init; }
	public string? State { get; init; }
	public StateCategory StateCategory { get; init; }
	/// <summary>The item was removed on the board (Azure DevOps "Removed" state).</summary>
	public bool IsRemoved { get; init; }
	public string? AssigneeId { get; init; }
	public string? AssigneeEmail { get; init; }
	public string? AssigneeName { get; init; }
	public string? SprintName { get; init; }
	public DateOnly? SprintStart { get; init; }
	public DateOnly? SprintEnd { get; init; }
	public decimal? OriginalEstimateHours { get; init; }
	public decimal? RemainingHours { get; init; }
	public decimal? CompletedHours { get; init; }
	public decimal? StoryPoints { get; init; }
	public string? Priority { get; init; }
	public string? ParentExternalId { get; init; }
	public DateTimeOffset? ChangedAt { get; init; }
	public DateTimeOffset? ClosedAt { get; init; }
}

/// <summary>
/// Hours to publish. <see cref="PreviousHours"/>/<see cref="PreviousRemainingSubtracted"/>/<see cref="ExistingWorklogId"/> describe what was
/// already published for the same entry (all zero/null the first time).
/// </summary>
public sealed record WorklogPush(
	string ExternalId,
	string? ExternalKey,
	DateOnly Date,
	decimal Hours,
	string? Comment,
	string? ExistingWorklogId = null,
	decimal PreviousHours = 0,
	decimal PreviousRemainingSubtracted = 0);

/// <summary>Jira: worklog id. Azure DevOps: hours actually subtracted from RemainingWork.</summary>
public sealed record WorklogPushResult(string? WorklogId, decimal RemainingSubtracted);

public sealed record WorklogRemoval(string ExternalId, string? ExternalKey, string? WorklogId, decimal Hours, decimal RemainingSubtracted);

/// <summary>Kind of failure of a board call.</summary>
public enum BoardErrorKind
{
	Authentication,
	NotFound,
	Unreachable,
	Remote,
}

/// <summary>
/// Failure talking to a board. <see cref="Message"/> is the text of <see cref="Code"/> in the current culture plus the technical detail of
/// the board (host, HTTP status, remote message); it never carries credentials.
/// </summary>
public sealed class BoardProviderException(BoardErrorKind kind, int? statusCode = null, string? remoteDetail = null, Exception? inner = null)
	: Exception(kind.ToString(), inner)
{
	public BoardErrorKind Kind { get; } = kind;
	public int? StatusCode { get; } = statusCode;

	/// <summary>What the board answered (or the host that did not answer), as is.</summary>
	public string? RemoteDetail { get; } = remoteDetail;

	public override string Message => string.IsNullOrWhiteSpace(RemoteDetail) ? ErrorTexts.Format(Code) : $"{ErrorTexts.Format(Code)} ({RemoteDetail})";

	/// <summary>Stable code (ErrorCodes.Boards) of the failure.</summary>
	public string Code => Kind switch
	{
		BoardErrorKind.Authentication => ErrorCodes.Boards.AuthenticationFailed,
		BoardErrorKind.NotFound => ErrorCodes.Boards.RemoteNotFound,
		BoardErrorKind.Unreachable => ErrorCodes.Boards.Unreachable,
		_ => ErrorCodes.Boards.RemoteError,
	};
}
