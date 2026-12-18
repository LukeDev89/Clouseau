using Quorum.Model.Common;
using Quorum.Model.Security;

namespace Quorum.Model.Communication;

/// <summary>Notification for a user (notification bell).</summary>
public class Notification : AuditableEntity
{
	public Guid UserId { get; set; }
	public User User { get; set; } = null!;
	/// <summary>Notification type code (NotificationKinds); a string so each module can add its own.</summary>
	public string Kind { get; set; } = string.Empty;
	public string Title { get; set; } = string.Empty;
	public string? Body { get; set; }
	/// <summary>Relative web route the notification links to.</summary>
	public string? Link { get; set; }
	public bool IsRead { get; set; }
	public DateTimeOffset? ReadAt { get; set; }
}
