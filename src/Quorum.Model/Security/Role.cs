using Quorum.Model.Common;

namespace Quorum.Model.Security;

/// <summary>Role with un conjunto de permissions.</summary>
public class Role : AuditableEntity
{
	public string Name { get; set; } = string.Empty;
	public string? Description { get; set; }
	/// <summary>Role de fábrica: sus permissions los sincroniza la seed with QuorumPermissions.RoleMatrix y no se editan.</summary>
	public bool IsSystem { get; set; }
	public List<RolePermission> Permissions { get; set; } = [];
	public List<UserRole> UserRoles { get; set; } = [];
}
