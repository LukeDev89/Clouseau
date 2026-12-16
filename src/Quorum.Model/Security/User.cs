using Quorum.Model.Common;
using Quorum.Model.People;

namespace Quorum.Model.Security;

/// <summary>User del system (login own).</summary>
public class User : AuditableEntity
{
	/// <summary>Name de user para start sesión (único, sin distinguir mayúsculas al search).</summary>
	public string UserName { get; set; } = string.Empty;
	public string? Email { get; set; }
	/// <summary>Name visible (si has person asociada, el de la person).</summary>
	public string DisplayName { get; set; } = string.Empty;
	public string PasswordHash { get; set; } = string.Empty;
	public bool IsActive { get; set; } = true;
	public bool MustChangePassword { get; set; }
	public DateTimeOffset? LastLoginAt { get; set; }
	public int FailedLoginAttempts { get; set; }
	/// <summary>Locked to this instante por attempts fallidos.</summary>
	public DateTimeOffset? LockoutEnd { get; set; }
	public Guid? PersonId { get; set; }
	public Person? Person { get; set; }
	/// <summary>Language preferido (es/en); null = el del navegador.</summary>
	public string? PreferredCulture { get; set; }
	public List<UserRole> UserRoles { get; set; } = [];
	public List<UserSession> Sessions { get; set; } = [];
}
