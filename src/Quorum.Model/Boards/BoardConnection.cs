using Quorum.Model.Common;

namespace Quorum.Model.Boards;

/// <summary>Conexión a un tablero externo (Azure DevOps o Jira).</summary>
public class BoardConnection : AuditableEntity
{
	public string Name { get; set; } = string.Empty;
	public BoardProvider Provider { get; set; }
	/// <summary>https://dev.azure.com/{org} o https://{site}.atlassian.net</summary>
	public string BaseUrl { get; set; } = string.Empty;
	/// <summary>Jira: mail del user del token.</summary>
	public string? UserEmail { get; set; }
	/// <summary>Token cifrado with DataProtection (propósito Quorum.Boards). Nunca se devuelve al client.</summary>
	public string? EncryptedToken { get; set; }
	/// <summary>Jira: field del sprint (por default customfield_10020).</summary>
	public string? SprintField { get; set; }
	/// <summary>Jira: field de story points.</summary>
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
