using Quorum.Model.Comun;

namespace Quorum.Model.Seguridad;

/// <summary>Sesión iniciada (refresh token rotativo y revocable). El JWT lleva su Id en el claim sid.</summary>
public class UserSession : AuditableEntity
{
	public Guid UserId { get; set; }
	public User User { get; set; } = null!;
	/// <summary>SHA-256 del refresh token vigente (nunca se guarda el token).</summary>
	public string RefreshTokenHash { get; set; } = string.Empty;
	/// <summary>Hash del refresh token anterior: si alguien lo reusa, la sesión se revoca (robo).</summary>
	public string? PreviousRefreshTokenHash { get; set; }
	public DateTimeOffset ExpiresAt { get; set; }
	public DateTimeOffset LastUsedAt { get; set; }
	public DateTimeOffset? RevokedAt { get; set; }
	public string? RevokedReason { get; set; }
	public bool RememberMe { get; set; }
	public string? UserAgent { get; set; }
	public string? IpAddress { get; set; }
}
