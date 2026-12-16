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
	public string? Error { get; set; }
}
