using Quorum.Model.Comun;

namespace Quorum.Model.Tableros;

/// <summary>
/// What was published to an external board for a time entry. It lives apart from the TimeEntry so the board can be cleaned up even after the
/// entry is deleted (Jira: worklog id; Azure DevOps: hours added to CompletedWork and subtracted from RemainingWork).
/// </summary>
public class PublishedWorklog : AuditableEntity
{
	/// <summary>Time entry (no foreign key: the entry may already be deleted when the worklog is withdrawn).</summary>
	public Guid TimeEntryId { get; set; }
	public Guid WorkItemId { get; set; }
	public Guid ConnectionId { get; set; }
	public BoardProvider Provider { get; set; }
	/// <summary>Jira: worklog id. Azure DevOps: null.</summary>
	public string? ExternalWorklogId { get; set; }
	public decimal Hours { get; set; }
	/// <summary>Azure DevOps: hours actually subtracted from RemainingWork (never below zero), to restore them when withdrawn.</summary>
	public decimal RemainingSubtracted { get; set; }
	public DateTimeOffset? PublishedAt { get; set; }
	/// <summary>Last provider error (without secrets), null when the last attempt succeeded.</summary>
	public string? LastError { get; set; }
	public int Attempts { get; set; }
}
