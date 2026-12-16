using Quorum.Model.Comun;

namespace Quorum.Model.Seguridad;

/// <summary>Registro de acciones sensibles (solo se agrega, nunca se modifica).</summary>
public class AuditLog : Entity
{
	public Guid? UserId { get; set; }
	public User? User { get; set; }
	public string? UserName { get; set; }
	public string Action { get; set; } = string.Empty;
	public string? EntityType { get; set; }
	public string? EntityId { get; set; }
	/// <summary>Detalle en JSON (sin secretos).</summary>
	public string? Data { get; set; }
	public DateTimeOffset At { get; set; }
	public string? IpAddress { get; set; }
}
