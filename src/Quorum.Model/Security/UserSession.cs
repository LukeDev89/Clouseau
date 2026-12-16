using Quorum.Model.Common;

namespace Quorum.Model.Security;

/// <summary>Signed-in session (rotating, revocable refresh token). The JWT carries its Id in the sid claim.</summary>
public class UserSession : AuditableEntity
{
	public Guid UserId { get; set; }
	public User User { get; set; } = null!;
	/// <summary>SHA-256 of the current refresh token (the token itself is never stored).</summary>
	public string RefreshTokenHash { get; set; } = string.Empty;
	/// <summary>Hash of the previous refresh token: if someone reuses it, the session is revoked (theft).</summary>
	public string? PreviousRefreshTokenHash { get; set; }
	public DateTimeOffset ExpiresAt { get; set; }
	public DateTimeOffset LastUsedAt { get; set; }
	public DateTimeOffset? RevokedAt { get; set; }
	public string? RevokedReason { get; set; }
	public bool RememberMe { get; set; }
	public string? UserAgent { get; set; }
	public string? IpAddress { get; set; }
}
