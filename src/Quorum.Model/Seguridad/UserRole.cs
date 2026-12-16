using Quorum.Model.Comun;

namespace Quorum.Model.Seguridad;

/// <summary>Rol asignado a un usuario.</summary>
public class UserRole : AuditableEntity
{
	public Guid UserId { get; set; }
	public User User { get; set; } = null!;
	public Guid RoleId { get; set; }
	public Role Role { get; set; } = null!;
}
