namespace Quorum.Model.Settings;

/// <summary>Status de un mail en la queue (MailOutbox). Failed = se agotaron los reintentos.</summary>
public enum MailStatus
{
	Pending,
	Sent,
	Failed,
}
