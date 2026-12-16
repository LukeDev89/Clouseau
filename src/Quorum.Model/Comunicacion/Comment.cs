using Quorum.Model.Comun;
using Quorum.Model.Seguridad;

namespace Quorum.Model.Comunicacion;

/// <summary>Comentario de una publicación (puede responder a otro).</summary>
public class Comment : AuditableEntity
{
	public Guid PostId { get; set; }
	public Post Post { get; set; } = null!;
	public Guid? ParentCommentId { get; set; }
	public Comment? ParentComment { get; set; }
	public Guid AuthorUserId { get; set; }
	public User AuthorUser { get; set; } = null!;
	public string Body { get; set; } = string.Empty;
	public DateTimeOffset? EditedAt { get; set; }
	public DateTimeOffset? DeletedAt { get; set; }
}
