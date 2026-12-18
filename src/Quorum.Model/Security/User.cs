using Quorum.Model.Common;
using Quorum.Model.People;

namespace Quorum.Model.Security;

/// <summary>System user (own login).</summary>
public class User : AuditableEntity
{
	/// <summary>Username for signing in (unique, case-insensitive lookup).</summary>
	public string UserName { get; set; } = string.Empty;
	public string? Email { get; set; }
	/// <summary>Display name (the person's name if a person is linked).</summary>
	public string DisplayName { get; set; } = string.Empty;
	public string PasswordHash { get; set; } = string.Empty;
	public bool IsActive { get; set; } = true;
	public bool MustChangePassword { get; set; }
	public DateTimeOffset? LastLoginAt { get; set; }
	public int FailedLoginAttempts { get; set; }
	/// <summary>Locked until this instant due to failed attempts.</summary>
	public DateTimeOffset? LockoutEnd { get; set; }
	public Guid? PersonId { get; set; }
	public Person? Person { get; set; }
	/// <summary>Preferred language (es/en); null = the browser's.</summary>
	public string? PreferredCulture { get; set; }
	public List<UserRole> UserRoles { get; set; } = [];
	public List<UserSession> Sessions { get; set; } = [];
}
