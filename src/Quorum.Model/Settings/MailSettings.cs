using Quorum.Model.Common;

namespace Quorum.Model.Settings;

/// <summary>Configuración de mail del client (una sola row).</summary>
public class MailSettings : AuditableEntity
{
	public MailProvider Provider { get; set; }
	public string? Host { get; set; }
	public int Port { get; set; } = 587;
	public string? User { get; set; }
	/// <summary>Contraseña SMTP (o secret de la app en Microsoft 365) cifrada with DataProtection. Nunca viaja al client.</summary>
	public string? EncryptedPassword { get; set; }
	public string? FromAddress { get; set; }
	public string? FromName { get; set; }
	public bool UseTls { get; set; } = true;
	/// <summary>Microsoft 365: directory (tenant) de Entra.</summary>
	public string? TenantId { get; set; }
	/// <summary>Microsoft 365: id de la app registrada.</summary>
	public string? ClientId { get; set; }
}
