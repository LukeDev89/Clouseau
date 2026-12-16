using Quorum.Model.Comun;

namespace Quorum.Model.Seguridad;

/// <summary>Token de recuperación de contraseña enviado por correo (se guarda su hash).</summary>
public class PasswordResetToken : AuditableEntity
{
	public Guid UserId { get; set; }
	public User User { get; set; } = null!;
	public string TokenHash { get; set; } = string.Empty;
	public DateTimeOffset ExpiresAt { get; set; }
	public DateTimeOffset? UsedAt { get; set; }
}
