using Quorum.Model.Comun;
using Quorum.Model.Sistema;

namespace Quorum.Model.Comunicacion;

/// <summary>Adjunto de una publicación.</summary>
public class PostAttachment : AuditableEntity
{
	public Guid PostId { get; set; }
	public Post Post { get; set; } = null!;
	public Guid FileId { get; set; }
	public StoredFile File { get; set; } = null!;
}
