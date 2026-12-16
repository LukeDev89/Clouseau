using Quorum.Model.Common;
using Quorum.Model.Security;

namespace Quorum.Model.Communication;

/// <summary>Comment de una publicación (can responder a other).</summary>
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
