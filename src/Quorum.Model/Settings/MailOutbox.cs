using Quorum.Model.Common;

namespace Quorum.Model.Settings;

/// <summary>Outgoing mail queue (processed by a worker with retries).</summary>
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

/// <summary>Attachment of a queued mail (stored with the mail so sending can be retried).</summary>
public class MailOutboxAttachment : AuditableEntity
{
	public Guid MailOutboxId { get; set; }
	public string FileName { get; set; } = string.Empty;
	public string ContentType { get; set; } = "application/octet-stream";
	public byte[] Content { get; set; } = [];
}
