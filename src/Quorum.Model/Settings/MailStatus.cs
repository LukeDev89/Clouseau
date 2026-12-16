namespace Quorum.Model.Settings;

/// <summary>Status of a mail in the queue (MailOutbox). Failed = retries exhausted.</summary>
public enum MailStatus
{
	Pending,
	Sent,
	Failed,
}
