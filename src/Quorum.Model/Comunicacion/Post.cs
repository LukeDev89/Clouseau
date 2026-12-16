using Quorum.Model.Comun;
using Quorum.Model.Seguridad;

namespace Quorum.Model.Comunicacion;

/// <summary>Publicación del muro.</summary>
public class Post : AuditableEntity
{
	public Guid ChannelId { get; set; }
	public Channel Channel { get; set; } = null!;
	public Guid AuthorUserId { get; set; }
	public User AuthorUser { get; set; } = null!;
	/// <summary>Optional title (forum style).</summary>
	public string? Title { get; set; }
	/// <summary>Markdown sin HTML crudo.</summary>
	public string Body { get; set; } = string.Empty;
	public bool IsPinned { get; set; }
	public bool IsAnnouncement { get; set; }
	public DateTimeOffset? EditedAt { get; set; }
	public DateTimeOffset? DeletedAt { get; set; }
	public string? RelatedType { get; set; }
	public Guid? RelatedId { get; set; }
	public List<PostAttachment> Attachments { get; set; } = [];
	public List<Comment> Comments { get; set; } = [];
}
