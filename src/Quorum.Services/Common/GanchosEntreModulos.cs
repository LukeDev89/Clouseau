namespace Quorum.Services.Common;

/// <summary>
/// Sends to the external board (Azure DevOps / Jira) the hours logged on a synced work item.
/// Implemented by the Boards module (there can be zero or more registered implementations); the TimeTracking module
/// calls it by resolving <c>IEnumerable&lt;IExternalHoursPublisher&gt;</c>, so neither depends on the other.
/// </summary>
public interface IExternalHoursPublisher
{
	/// <summary>Publishes (or updates) the hours of the time entry on the board. Must not throw on provider errors: it logs them.</summary>
	Task PublishAsync(Guid timeEntryId, CancellationToken cancellationToken = default);

	/// <summary>Removes from the board what was published for a deleted time entry, if the provider allows it.</summary>
	Task WithdrawAsync(Guid timeEntryId, CancellationToken cancellationToken = default);
}

/// <summary>Wall post made by another module (for example, Reports when publishing a RAG).</summary>
/// <param name="Kind">Channel kind: General, Announcements, Team or Project.</param>
/// <param name="TeamId">Team, if it is a team channel.</param>
/// <param name="ProjectId">Project, if it is a project channel.</param>
/// <param name="AuthorUserId">Author user.</param>
/// <param name="Body">Markdown text (no raw HTML).</param>
/// <param name="RelatedType">Related entity (for example "RagReport").</param>
/// <param name="RelatedId">Id of the related entity.</param>
public sealed record SystemPost(
	string Kind,
	Guid? TeamId,
	Guid? ProjectId,
	Guid AuthorUserId,
	string Body,
	string? RelatedType = null,
	Guid? RelatedId = null);

/// <summary>
/// Posts on the wall from another module. Implemented by Communication (creates the team or project channel if missing).
/// Always registered (Communication); tests can replace it.
/// </summary>
public interface IWallPublisher
{
	/// <summary>Creates the post and returns its Id.</summary>
	Task<Guid> PublishAsync(SystemPost post, CancellationToken cancellationToken = default);
}
