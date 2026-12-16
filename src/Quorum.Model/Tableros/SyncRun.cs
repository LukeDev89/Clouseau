using Quorum.Model.Comun;

namespace Quorum.Model.Tableros;

/// <summary>Ejecución de una sincronización.</summary>
public class SyncRun : AuditableEntity
{
	public Guid ConnectionId { get; set; }
	public BoardConnection Connection { get; set; } = null!;
	public DateTimeOffset StartedAt { get; set; }
	public DateTimeOffset? FinishedAt { get; set; }
	public SyncStatus Status { get; set; }
	public int ItemsUpserted { get; set; }
	/// <summary>Items marked inactive because they left the board scope.</summary>
	public int ItemsDeactivated { get; set; }
	/// <summary>Who started it: "Worker" or the user name of a manual sync.</summary>
	public string? Trigger { get; set; }
	/// <summary>Stable error code (ErrorCodes.Boards) of a failed run.</summary>
	public string? ErrorCode { get; set; }
	public string? Error { get; set; }
}
