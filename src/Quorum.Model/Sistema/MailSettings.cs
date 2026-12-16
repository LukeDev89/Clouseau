using Quorum.Model.Comun;

namespace Quorum.Model.Sistema;

/// <summary>Configuración de correo del cliente (una sola fila).</summary>
public class MailSettings : AuditableEntity
{
	public MailProvider Provider { get; set; }
	public string? Host { get; set; }
	public int Port { get; set; } = 587;
	public string? User { get; set; }
	/// <summary>Contraseña SMTP (o secreto de la app en Microsoft 365) cifrada con DataProtection. Nunca viaja al cliente.</summary>
	public string? EncryptedPassword { get; set; }
	public string? FromAddress { get; set; }
	public string? FromName { get; set; }
	public bool UseTls { get; set; } = true;
	/// <summary>Microsoft 365: directorio (tenant) de Entra.</summary>
	public string? TenantId { get; set; }
	/// <summary>Microsoft 365: id de la app registrada.</summary>
	public string? ClientId { get; set; }
}
