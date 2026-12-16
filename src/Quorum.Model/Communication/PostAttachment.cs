using Quorum.Model.Common;
using Quorum.Model.Settings;

namespace Quorum.Model.Communication;

/// <summary>Attachment de una publicación.</summary>
public class PostAttachment : AuditableEntity
{
	public Guid PostId { get; set; }
	public Post Post { get; set; } = null!;
	public Guid FileId { get; set; }
	public StoredFile File { get; set; } = null!;
}
