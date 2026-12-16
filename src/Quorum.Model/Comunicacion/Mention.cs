using Quorum.Model.Comun;
using Quorum.Model.Seguridad;

namespace Quorum.Model.Comunicacion;

/// <summary>Mención a un usuario en una publicación o comentario.</summary>
public class Mention : AuditableEntity
{
	public ContentTargetType TargetType { get; set; }
	public Guid TargetId { get; set; }
	public Guid MentionedUserId { get; set; }
	public User MentionedUser { get; set; } = null!;
}
