using Quorum.Model.Common;
using Quorum.Model.Security;

namespace Quorum.Model.Communication;

/// <summary>Mention of a user in a post or comment.</summary>
public class Mention : AuditableEntity
{
	public ContentTargetType TargetType { get; set; }
	public Guid TargetId { get; set; }
	public Guid MentionedUserId { get; set; }
	public User MentionedUser { get; set; } = null!;
}
