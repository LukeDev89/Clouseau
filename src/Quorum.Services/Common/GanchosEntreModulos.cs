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
