namespace Quorum.Model.Sistema;

/// <summary>Estado de un correo en la cola (MailOutbox). Failed = se agotaron los reintentos.</summary>
public enum MailStatus
{
	Pending,
	Sent,
	Failed,
}
