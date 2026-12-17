using Quorum.Model.Common;
using Quorum.Model.Security;

namespace Quorum.Model.Communication;

/// <summary>Answers of a user to the form of an announcement: one per user and post, editable.</summary>
public class PostFormResponse : AuditableEntity
{
	public Guid PostId { get; set; }
	public Post Post { get; set; } = null!;
	public Guid UserId { get; set; }
	public User User { get; set; } = null!;
	public DateTimeOffset? EditedAt { get; set; }
	public List<PostFormAnswer> Answers { get; set; } = [];
}
