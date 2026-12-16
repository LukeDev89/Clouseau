using Quorum.Model.Common;

namespace Quorum.Model.Security;

/// <summary>Permission assigned to a role.</summary>
public class RolePermission : AuditableEntity
{
	public Guid RoleId { get; set; }
	public Role Role { get; set; } = null!;
	/// <summary>Module.Action code (QuorumPermissions).</summary>
	public string Permission { get; set; } = string.Empty;
}
