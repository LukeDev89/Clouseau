using Quorum.Model.Common;
using Quorum.Model.Security;

namespace Quorum.Model.Communication;

/// <summary>Last daily digest e-mail sent to a user (one row per user).</summary>
public class NotificationDigestState : AuditableEntity
{
	public Guid UserId { get; set; }
	public User User { get; set; } = null!;
	public DateTimeOffset LastSentAt { get; set; }
}
