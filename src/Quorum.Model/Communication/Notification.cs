using Quorum.Model.Common;
using Quorum.Model.Security;

namespace Quorum.Model.Communication;

/// <summary>Aviso para un user (notificationBell).</summary>
public class Notification : AuditableEntity
{
	public Guid UserId { get; set; }
	public User User { get; set; } = null!;
	/// <summary>Código del type de aviso (NotificationKinds); string para que each módulo agregue los suyos.</summary>
	public string Kind { get; set; } = string.Empty;
	public string Title { get; set; } = string.Empty;
	public string? Body { get; set; }
	/// <summary>Route relativa de la web a la que lleva el aviso.</summary>
	public string? Link { get; set; }
	public bool IsRead { get; set; }
	public DateTimeOffset? ReadAt { get; set; }
}
