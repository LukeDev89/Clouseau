namespace Quorum.Model.Settings;

/// <summary>Client's mail provider: own SMTP or Microsoft 365 (Graph, client credentials).</summary>
public enum MailProvider
{
	Smtp,
	Microsoft365,
}
