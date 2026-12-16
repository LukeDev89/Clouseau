using Quorum.Model.Common;
using Quorum.Model.Security;

namespace Quorum.Model.Communication;

/// <summary>Wall post.</summary>
public class Post : AuditableEntity
{
	public Guid ChannelId { get; set; }
	public Channel Channel { get; set; } = null!;
	public Guid AuthorUserId { get; set; }
	public User AuthorUser { get; set; } = null!;
	/// <summary>Optional title (forum style).</summary>
	public string? Title { get; set; }
	/// <summary>Markdown without raw HTML.</summary>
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
