using Quorum.Model.Common;

namespace Quorum.Model.Security;

/// <summary>Password recovery token sent by e-mail (only its hash is stored).</summary>
public class PasswordResetToken : AuditableEntity
{
	public Guid UserId { get; set; }
	public User User { get; set; } = null!;
	public string TokenHash { get; set; } = string.Empty;
	public DateTimeOffset ExpiresAt { get; set; }
	public DateTimeOffset? UsedAt { get; set; }
}
