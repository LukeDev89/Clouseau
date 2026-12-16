using Quorum.Model.Comun;
using Quorum.Model.Seguridad;

namespace Quorum.Model.Comunicacion;

/// <summary>Reacción a una publicación o comentario.</summary>
public class Reaction : AuditableEntity
{
	public ContentTargetType TargetType { get; set; }
	public Guid TargetId { get; set; }
	public Guid UserId { get; set; }
	public User User { get; set; } = null!;
	public string Emoji { get; set; } = string.Empty;
}
