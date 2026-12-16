using Quorum.Model.Common;
using Quorum.Model.Security;

namespace Quorum.Model.Communication;

/// <summary>Preferencia de un user para un type de aviso.</summary>
public class NotificationPreference : AuditableEntity
{
	public Guid UserId { get; set; }
	public User User { get; set; } = null!;
	public string Kind { get; set; } = string.Empty;
	public bool InApp { get; set; } = true;
	public bool Email { get; set; }
}
