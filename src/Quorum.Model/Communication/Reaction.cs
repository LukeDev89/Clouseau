using Quorum.Model.Common;
using Quorum.Model.Security;

namespace Quorum.Model.Communication;

/// <summary>Reacción a una publicación o comment.</summary>
public class Reaction : AuditableEntity
{
	public ContentTargetType TargetType { get; set; }
	public Guid TargetId { get; set; }
	public Guid UserId { get; set; }
	public User User { get; set; } = null!;
	public string Emoji { get; set; } = string.Empty;
}
