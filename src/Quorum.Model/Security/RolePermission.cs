using Quorum.Model.Common;

namespace Quorum.Model.Security;

/// <summary>Permission assigned a un role.</summary>
public class RolePermission : AuditableEntity
{
	public Guid RoleId { get; set; }
	public Role Role { get; set; } = null!;
	/// <summary>Código Modulo.Action (QuorumPermissions).</summary>
	public string Permission { get; set; } = string.Empty;
}
