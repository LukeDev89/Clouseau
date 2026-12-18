using Quorum.Model.Common;
using Quorum.Model.Security;

namespace Quorum.Model.Communication;

/// <summary>Wall post: an HR announcement or a post of a team lead on the team wall.</summary>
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
	/// <summary>Pinned on top of the wall (only HR announcements).</summary>
	public bool IsPinned { get; set; }
	public bool IsAnnouncement { get; set; }
	public DateTimeOffset? EditedAt { get; set; }
	/// <summary>Removed (logical delete): it is no longer listed, the comments and answers stay for the record.</summary>
	public DateTimeOffset? DeletedAt { get; set; }
	public List<PostAttachment> Attachments { get; set; } = [];
	public List<Comment> Comments { get; set; } = [];
	/// <summary>Optional form of an announcement (in order).</summary>
	public List<PostQuestion> Questions { get; set; } = [];
}
