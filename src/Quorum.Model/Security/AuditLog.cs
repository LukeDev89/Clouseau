using Quorum.Model.Common;

namespace Quorum.Model.Security;

/// <summary>Log of sensitive actions (append-only, never modified).</summary>
public class AuditLog : Entity
{
	public Guid? UserId { get; set; }
	public User? User { get; set; }
	public string? UserName { get; set; }
	public string Action { get; set; } = string.Empty;
	public string? EntityType { get; set; }
	public string? EntityId { get; set; }
	/// <summary>Detail as JSON (no secrets).</summary>
	public string? Data { get; set; }
	public DateTimeOffset At { get; set; }
	public string? IpAddress { get; set; }
}
