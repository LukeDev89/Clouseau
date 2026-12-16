using Quorum.Model.Comun;
using Quorum.Model.Personas;

namespace Quorum.Model.Seguridad;

/// <summary>Usuario del sistema (login propio).</summary>
public class User : AuditableEntity
{
	/// <summary>Nombre de usuario para iniciar sesión (único, sin distinguir mayúsculas al buscar).</summary>
	public string UserName { get; set; } = string.Empty;
	public string? Email { get; set; }
	/// <summary>Nombre visible (si tiene persona asociada, el de la persona).</summary>
	public string DisplayName { get; set; } = string.Empty;
	public string PasswordHash { get; set; } = string.Empty;
	public bool IsActive { get; set; } = true;
	public bool MustChangePassword { get; set; }
	public DateTimeOffset? LastLoginAt { get; set; }
	public int FailedLoginAttempts { get; set; }
	/// <summary>Bloqueado hasta este instante por intentos fallidos.</summary>
	public DateTimeOffset? LockoutEnd { get; set; }
	public Guid? PersonId { get; set; }
	public Person? Person { get; set; }
	/// <summary>Idioma preferido (es/en); null = el del navegador.</summary>
	public string? PreferredCulture { get; set; }
	public List<UserRole> UserRoles { get; set; } = [];
	public List<UserSession> Sessions { get; set; } = [];
}
