using Quorum.Model.Common;

namespace Quorum.Model.Security;

/// <summary>Role with a set of permissions.</summary>
public class Role : AuditableEntity
{
	public string Name { get; set; } = string.Empty;
	public string? Description { get; set; }
	/// <summary>Built-in role: its permissions are synced by the seed from QuorumPermissions.RoleMatrix and cannot be edited.</summary>
	public bool IsSystem { get; set; }
	public List<RolePermission> Permissions { get; set; } = [];
	public List<UserRole> UserRoles { get; set; } = [];
}
