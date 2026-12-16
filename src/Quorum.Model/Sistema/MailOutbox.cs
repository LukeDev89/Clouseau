using Quorum.Model.Comun;

namespace Quorum.Model.Sistema;

/// <summary>Cola de correos salientes (la procesa un worker con reintentos).</summary>
public class MailOutbox : AuditableEntity
{
	public string To { get; set; } = string.Empty;
	public string Subject { get; set; } = string.Empty;
	public string HtmlBody { get; set; } = string.Empty;
	public MailStatus Status { get; set; }
	public int Attempts { get; set; }
	public string? LastError { get; set; }
	public DateTimeOffset? SentAt { get; set; }
	public DateTimeOffset? NextAttemptAt { get; set; }
	public string? Category { get; set; }
}
