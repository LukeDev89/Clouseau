using Quorum.Model.Comun;

namespace Quorum.Model.Seguridad;

/// <summary>Permiso asignado a un rol.</summary>
public class RolePermission : AuditableEntity
{
	public Guid RoleId { get; set; }
	public Role Role { get; set; } = null!;
	/// <summary>Código Modulo.Accion (QuorumPermissions).</summary>
	public string Permission { get; set; } = string.Empty;
}
