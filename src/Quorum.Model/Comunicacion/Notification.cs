using Quorum.Model.Comun;
using Quorum.Model.Seguridad;

namespace Quorum.Model.Comunicacion;

/// <summary>Aviso para un usuario (campana).</summary>
public class Notification : AuditableEntity
{
	public Guid UserId { get; set; }
	public User User { get; set; } = null!;
	/// <summary>Código del tipo de aviso (NotificationKinds); string para que cada módulo agregue los suyos.</summary>
	public string Kind { get; set; } = string.Empty;
	public string Title { get; set; } = string.Empty;
	public string? Body { get; set; }
	/// <summary>Ruta relativa de la web a la que lleva el aviso.</summary>
	public string? Link { get; set; }
	public bool IsRead { get; set; }
	public DateTimeOffset? ReadAt { get; set; }
}
