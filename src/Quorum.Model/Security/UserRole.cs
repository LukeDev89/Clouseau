using Quorum.Model.Common;

namespace Quorum.Model.Security;

/// <summary>Role assigned a un user.</summary>
public class UserRole : AuditableEntity
{
	public Guid UserId { get; set; }
	public User User { get; set; } = null!;
	public Guid RoleId { get; set; }
	public Role Role { get; set; } = null!;
}
