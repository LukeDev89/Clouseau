using Quorum.Model.Comun;
using Quorum.Model.Seguridad;

namespace Quorum.Model.Comunicacion;

/// <summary>Preferencia de un usuario para un tipo de aviso.</summary>
public class NotificationPreference : AuditableEntity
{
	public Guid UserId { get; set; }
	public User User { get; set; } = null!;
	public string Kind { get; set; } = string.Empty;
	public bool InApp { get; set; } = true;
	public bool Email { get; set; }
}
