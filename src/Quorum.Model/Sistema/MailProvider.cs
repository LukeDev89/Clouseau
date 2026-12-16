namespace Quorum.Model.Sistema;

/// <summary>Proveedor de correo del cliente: SMTP propio o Microsoft 365 (Graph, client credentials).</summary>
public enum MailProvider
{
	Smtp,
	Microsoft365,
}
