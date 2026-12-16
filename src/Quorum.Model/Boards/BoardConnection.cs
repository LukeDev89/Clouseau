using Quorum.Model.Common;

namespace Quorum.Model.Boards;

/// <summary>Connection to an external board (Azure DevOps or Jira).</summary>
public class BoardConnection : AuditableEntity
{
	public string Name { get; set; } = string.Empty;
	public BoardProvider Provider { get; set; }
	/// <summary>https://dev.azure.com/{org} or https://{site}.atlassian.net</summary>
	public string BaseUrl { get; set; } = string.Empty;
	/// <summary>Jira: e-mail of the token's user.</summary>
	public string? UserEmail { get; set; }
	/// <summary>Token encrypted with DataProtection (purpose Quorum.Boards). Never returned to the client.</summary>
	public string? EncryptedToken { get; set; }
	/// <summary>Jira: sprint field (customfield_10020 by default).</summary>
	public string? SprintField { get; set; }
	/// <summary>Jira: story points field.</summary>
	public string? StoryPointsField { get; set; }
	public bool PushHoursBack { get; set; }
	public bool IsActive { get; set; } = true;
	public DateTimeOffset? LastSyncAt { get; set; }
	public SyncStatus? LastSyncStatus { get; set; }
	/// <summary>Stable error code (ErrorCodes.Boards) of the last failed sync.</summary>
	public string? LastSyncErrorCode { get; set; }
	public string? LastSyncError { get; set; }
	public List<SyncRun> Runs { get; set; } = [];
}
