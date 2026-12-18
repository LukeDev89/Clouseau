using Quorum.Model.Common;

namespace Quorum.Model.Settings;

/// <summary>Client's mail settings (a single row).</summary>
public class MailSettings : AuditableEntity
{
	public MailProvider Provider { get; set; }
	public string? Host { get; set; }
	public int Port { get; set; } = 587;
	public string? User { get; set; }
	/// <summary>SMTP password (or app secret in Microsoft 365) encrypted with DataProtection. Never sent to the client.</summary>
	public string? EncryptedPassword { get; set; }
	public string? FromAddress { get; set; }
	public string? FromName { get; set; }
	public bool UseTls { get; set; } = true;
	/// <summary>Microsoft 365: Entra directory (tenant).</summary>
	public string? TenantId { get; set; }
	/// <summary>Microsoft 365: id of the registered app.</summary>
	public string? ClientId { get; set; }
}
