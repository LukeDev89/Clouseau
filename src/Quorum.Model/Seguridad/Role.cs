using Quorum.Model.Comun;

namespace Quorum.Model.Seguridad;

/// <summary>Rol con un conjunto de permisos.</summary>
public class Role : AuditableEntity
{
	public string Name { get; set; } = string.Empty;
	public string? Description { get; set; }
	/// <summary>Rol de fábrica: sus permisos los sincroniza la semilla con QuorumPermissions.RoleMatrix y no se editan.</summary>
	public bool IsSystem { get; set; }
	public List<RolePermission> Permissions { get; set; } = [];
	public List<UserRole> UserRoles { get; set; } = [];
}
