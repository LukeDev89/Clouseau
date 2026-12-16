using Quorum.Model.Common;

namespace Quorum.Model.Settings;

/// <summary>Queue de correos salientes (la procesa un worker with reintentos).</summary>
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
	public List<MailOutboxAttachment> Attachments { get; set; } = [];
}

/// <summary>Attachment de un mail encolado (se guarda with el mail para poder reintentar el envío).</summary>
public class MailOutboxAttachment : AuditableEntity
{
	public Guid MailOutboxId { get; set; }
	public string FileName { get; set; } = string.Empty;
	public string ContentType { get; set; } = "application/octet-stream";
	public byte[] Content { get; set; } = [];
}
