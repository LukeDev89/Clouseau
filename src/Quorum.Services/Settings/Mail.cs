using System.Net;
using Bassline.Mail;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Quorum.Contracts.Common;
using Quorum.Contracts.Settings;
using Quorum.Model.Settings;
using Quorum.Services.Security;

namespace Quorum.Services.Settings;

/// <summary>Mail queue (MailOutbox). Enqueuing is cheap and does not fail because of the mail server: the worker sends and retries.</summary>
public interface IMailQueue
{
	Task EnqueueAsync(string to, string subject, string htmlBody, string? category = null, IReadOnlyCollection<MailAttachmentData>? attachments = null,
		CancellationToken cancellationToken = default);
}

/// <summary>Attachment of a queued mail.</summary>
public sealed record MailAttachmentData(string Name, string ContentType, byte[] Content);

public sealed class MailQueue(QuorumDbContext db, TimeProvider clock) : IMailQueue
{
	public async Task EnqueueAsync(string to, string subject, string htmlBody, string? category = null, IReadOnlyCollection<MailAttachmentData>? attachments = null,
		CancellationToken cancellationToken = default)
	{
		var item = new MailOutbox
		{
			To = to,
			Subject = subject.Length > 300 ? subject[..300] : subject,
			HtmlBody = htmlBody,
			Status = MailStatus.Pending,
			NextAttemptAt = clock.GetUtcNow(),
			Category = category,
		};
		foreach (var attachment in attachments ?? [])
			item.Attachments.Add(new MailOutboxAttachment { MailOutboxId = item.Id, FileName = attachment.Name, ContentType = attachment.ContentType, Content = attachment.Content });
		db.Set<MailOutbox>().Add(item);
		await db.SaveChangesAsync(cancellationToken);
	}
}

/// <summary>Actual sending of a message. The implementation builds a Bassline.Mail sender with the settings saved in the database.</summary>
public interface IQuorumMailTransport
{
	Task<BasslineMailResult> SendAsync(BasslineMailMessage message, CancellationToken cancellationToken = default);

	/// <summary>True if there is a mail server to send with (Configuration &gt; Mail or the <c>BasslineMail</c> section).</summary>
	Task<bool> IsConfiguredAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Bassline.Mail sender (<see cref="BasslineMailServiceCollectionExtensions.AddBasslineMail"/> + <see cref="IBasslineMailSender"/>) with the
/// settings of Configuration &gt; Mail (MailSettings, password encrypted with DataProtection). If nothing is saved it uses the
/// <c>BasslineMail</c> section of appsettings. The sender is built per send: a settings change applies to the next mail.
/// </summary>
public sealed class BasslineMailTransport(QuorumDbContext db, IMailSecretProtector secrets, IConfiguration configuration, ILoggerFactory loggers) : IQuorumMailTransport
{
	public async Task<BasslineMailResult> SendAsync(BasslineMailMessage message, CancellationToken cancellationToken = default)
	{
		var settings = await db.Set<MailSettings>().AsNoTracking().FirstOrDefaultAsync(cancellationToken);
		var services = new ServiceCollection();
		services.AddSingleton(loggers);
		services.AddLogging();
		services.AddBasslineMail(configuration, o =>
		{
			Apply(o, settings);
			o.MaxRetries = 1;
		});
		await using var provider = services.BuildServiceProvider();
		var sender = provider.GetRequiredService<IBasslineMailSender>();
		return await sender.SendAsync(message, cancellationToken);
	}

	public async Task<bool> IsConfiguredAsync(CancellationToken cancellationToken = default)
	{
		var settings = await db.Set<MailSettings>().AsNoTracking().FirstOrDefaultAsync(cancellationToken);
		var options = new BasslineMailOptions();
		configuration.GetSection(BasslineMailOptions.SectionName).Bind(options);
		Apply(options, settings);
		return options.IsConfigured && !string.IsNullOrWhiteSpace(options.FromAddress);
	}

	/// <summary>The settings saved in Configuration &gt; Mail win over the appsettings section.</summary>
	private void Apply(BasslineMailOptions o, MailSettings? settings)
	{
		if (settings is null || string.IsNullOrWhiteSpace(settings.FromAddress))
			return;
		var secret = secrets.Unprotect(settings.EncryptedPassword) ?? string.Empty;
		o.FromAddress = settings.FromAddress;
		o.FromName = settings.FromName ?? string.Empty;
		if (settings.Provider == MailProvider.Microsoft365)
		{
			o.Provider = "Graph";
			o.TenantId = settings.TenantId ?? string.Empty;
			o.ClientId = settings.ClientId ?? string.Empty;
			o.ClientSecret = secret;
		}
		else
		{
			o.Provider = "Smtp";
			o.SmtpHost = settings.Host ?? string.Empty;
			o.SmtpPort = settings.Port;
			o.SmtpUseSsl = settings.UseTls;
			o.SmtpUser = settings.User ?? string.Empty;
			o.SmtpPassword = secret;
		}
	}
}

/// <summary>Encrypts configuration secrets (SMTP password / Microsoft 365 secret) with DataProtection.</summary>
public interface IMailSecretProtector
{
	string? Protect(string? plain);
	string? Unprotect(string? protectedValue);
}

public sealed class MailSecretProtector(IDataProtectionProvider provider) : IMailSecretProtector
{
	private readonly IDataProtector _protector = provider.CreateProtector("Quorum.Mail");

	public string? Protect(string? plain) => string.IsNullOrEmpty(plain) ? null : _protector.Protect(plain);

	public string? Unprotect(string? protectedValue)
	{
		if (string.IsNullOrEmpty(protectedValue))
			return null;
		try
		{
			return _protector.Unprotect(protectedValue);
		}
		catch (System.Security.Cryptography.CryptographicException)
		{
			// DataProtection keys lost (another server): the password has to be entered again.
			return null;
		}
	}
}

/// <summary>Processes the queue: sends the pending ones and retries with increasing delay up to <see cref="MaxAttempts"/>.</summary>
public interface IMailOutboxProcessor
{
	Task<int> ProcessPendingAsync(int batchSize = 20, CancellationToken cancellationToken = default);
}

public sealed class MailOutboxProcessor(QuorumDbContext db, IQuorumMailTransport transport, TimeProvider clock, ILogger<MailOutboxProcessor> logger) : IMailOutboxProcessor
{
	public const int MaxAttempts = 6;

	public async Task<int> ProcessPendingAsync(int batchSize = 20, CancellationToken cancellationToken = default)
	{
		var now = clock.GetUtcNow();
		var pending = await db.Set<MailOutbox>()
			.Include(m => m.Attachments)
			.Where(m => m.Status == MailStatus.Pending && (m.NextAttemptAt == null || m.NextAttemptAt <= now))
			.OrderBy(m => m.CreatedAt)
			.Take(batchSize)
			.ToListAsync(cancellationToken);
		var sent = 0;
		foreach (var item in pending)
		{
			var message = new BasslineMailMessage { Subject = item.Subject, HtmlBody = item.HtmlBody, Category = item.Category };
			foreach (var to in item.To.Split([';', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
				message.To.Add(new MailRecipient(to));
			foreach (var attachment in item.Attachments)
				message.Attachments.Add(new MailAttachment { FileName = attachment.FileName, ContentType = attachment.ContentType, Content = attachment.Content });

			BasslineMailResult result;
			try
			{
				result = await transport.SendAsync(message, cancellationToken);
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				result = BasslineMailResult.Failed(ex.Message, transient: true);
			}

			item.Attempts++;
			if (result.IsSuccess)
			{
				item.Status = MailStatus.Sent;
				item.SentAt = clock.GetUtcNow();
				item.LastError = null;
				item.NextAttemptAt = null;
				sent++;
			}
			else
			{
				item.LastError = Truncate(result.Error, 2000);
				var giveUp = item.Attempts >= MaxAttempts || !result.IsTransient;
				item.Status = giveUp ? MailStatus.Failed : MailStatus.Pending;
				// 1, 2, 4, 8, 16 minutes.
				item.NextAttemptAt = giveUp ? null : clock.GetUtcNow().AddMinutes(Math.Pow(2, item.Attempts - 1));
				logger.LogWarning("Could not send mail {Id} (attempt {Attempt}): {Error}", item.Id, item.Attempts, result.Error);
			}
			await db.SaveChangesAsync(cancellationToken);
		}
		return sent;
	}

	private static string? Truncate(string? value, int max) => value is null || value.Length <= max ? value : value[..max];
}

/// <summary>Configuration &gt; Mail.</summary>
public interface IMailSettingsService
{
	Task<MailSettingsDto> GetAsync(CancellationToken cancellationToken = default);
	Task<MailSettingsDto> UpdateAsync(MailSettingsDto request, CancellationToken cancellationToken = default);
	Task<SendTestMailResponse> SendTestAsync(string to, CancellationToken cancellationToken = default);
	Task<PagedResult<MailOutboxItemDto>> OutboxAsync(PageQuery query, CancellationToken cancellationToken = default);
}

public sealed class MailSettingsService(QuorumDbContext db, IMailSecretProtector secrets, IQuorumMailTransport transport, IAuditLogger audit) : IMailSettingsService
{
	public async Task<MailSettingsDto> GetAsync(CancellationToken cancellationToken = default)
	{
		var s = await db.Set<MailSettings>().AsNoTracking().FirstOrDefaultAsync(cancellationToken) ?? new MailSettings();
		return new MailSettingsDto
		{
			Provider = s.Provider.ToString(),
			Host = s.Host,
			Port = s.Port,
			User = s.User,
			HasPassword = !string.IsNullOrEmpty(s.EncryptedPassword),
			FromAddress = s.FromAddress,
			FromName = s.FromName,
			UseTls = s.UseTls,
			TenantId = s.TenantId,
			ClientId = s.ClientId,
		};
	}

	public async Task<MailSettingsDto> UpdateAsync(MailSettingsDto request, CancellationToken cancellationToken = default)
	{
		var s = await db.Set<MailSettings>().FirstOrDefaultAsync(cancellationToken);
		if (s is null)
		{
			s = new MailSettings();
			db.Set<MailSettings>().Add(s);
		}
		s.Provider = Enum.TryParse<MailProvider>(request.Provider, true, out var provider) ? provider : MailProvider.Smtp;
		s.Host = Blank(request.Host);
		s.Port = request.Port is > 0 and < 65536 ? request.Port : 587;
		s.User = Blank(request.User);
		if (!string.IsNullOrEmpty(request.Password))
			s.EncryptedPassword = secrets.Protect(request.Password);
		s.FromAddress = Blank(request.FromAddress);
		s.FromName = Blank(request.FromName);
		s.UseTls = request.UseTls;
		s.TenantId = Blank(request.TenantId);
		s.ClientId = Blank(request.ClientId);
		await db.SaveChangesAsync(cancellationToken);
		// The password is never audited: only the fact that it changed.
		await audit.LogAsync(AuditActions.MailUpdated, nameof(MailSettings), s.Id.ToString(),
			new { s.Provider, s.Host, s.Port, s.User, s.FromAddress, passwordChanged = !string.IsNullOrEmpty(request.Password) }, cancellationToken);
		return await GetAsync(cancellationToken);
	}

	public async Task<SendTestMailResponse> SendTestAsync(string to, CancellationToken cancellationToken = default)
	{
		var message = new BasslineMailMessage
		{
			Subject = "Quorum: correo de prueba",
			HtmlBody = MailTemplates.Layout("Correo de prueba", "<p>Si leés este correo, la configuración de correo de Quorum funciona.</p>"),
			Category = "system.test",
		};
		message.To.Add(new MailRecipient(to));
		// The test is sent right away (without the queue) to show the result on screen.
		var result = await transport.SendAsync(message, cancellationToken);
		return new SendTestMailResponse(result.IsSuccess, result.IsSuccess ? null : result.Error);
	}

	public async Task<PagedResult<MailOutboxItemDto>> OutboxAsync(PageQuery query, CancellationToken cancellationToken = default) =>
		await db.Set<MailOutbox>().AsNoTracking()
			.OrderByDescending(m => m.CreatedAt)
			.Select(m => new MailOutboxItemDto(m.Id, m.To, m.Subject, m.Status.ToString(), m.Attempts, m.LastError, m.CreatedAt, m.SentAt))
			.ToPagedResultAsync(query, cancellationToken);

	private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

/// <summary>HTML mail templates with the brand style (blue #2563eb, Inter).</summary>
public static class MailTemplates
{
	private static string E(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);

	/// <summary>Common structure: header with the brand, content and footer. <paramref name="bodyHtml"/> comes already encoded.</summary>
	public static string Layout(string title, string bodyHtml, string? buttonText = null, string? buttonUrl = null)
	{
		var button = string.IsNullOrWhiteSpace(buttonText) || string.IsNullOrWhiteSpace(buttonUrl)
			? string.Empty
			: $"""<p style="margin:28px 0"><a href="{E(buttonUrl)}" style="background:#2563eb;color:#ffffff;text-decoration:none;padding:12px 22px;border-radius:8px;font-weight:600;display:inline-block">{E(buttonText)}</a></p>""";
		return $"""
			<!DOCTYPE html>
			<html lang="es"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>{E(title)}</title></head>
			<body style="margin:0;padding:0;background:#F7FAFC;font-family:Inter,'Segoe UI',Roboto,Helvetica,Arial,sans-serif;color:#1f2937">
			<table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background:#F7FAFC;padding:32px 0"><tr><td align="center">
			<table role="presentation" width="600" cellpadding="0" cellspacing="0" style="max-width:600px;width:100%;background:#ffffff;border:1px solid #e5e8f0;border-radius:12px;overflow:hidden">
			<tr><td style="background:#2563eb;padding:20px 32px;color:#ffffff;font-size:22px;font-weight:700;letter-spacing:-0.02em">Quorum</td></tr>
			<tr><td style="padding:32px">
			<h1 style="margin:0 0 16px;font-size:20px;font-weight:700;color:#1f2937">{E(title)}</h1>
			<div style="font-size:15px;line-height:1.6;color:#1f2937">{bodyHtml}</div>
			{button}
			</td></tr>
			<tr><td style="padding:16px 32px;background:#F8F9FA;border-top:1px solid #e5e8f0;font-size:12px;color:#6b7280">Este correo lo envió Quorum automáticamente. No respondas a esta dirección.</td></tr>
			</table></td></tr></table></body></html>
			""";
	}

	public static string PasswordReset(string name, string link, int minutes) =>
		Layout("Restablecer contraseña",
			$"<p>Hola {E(name)},</p><p>Recibimos un pedido para restablecer tu contraseña de Quorum. El enlace vale por {minutes} minutos.</p><p>Si no lo pediste vos, ignorá este correo: tu contraseña no cambia.</p>",
			"Elegir una contraseña nueva", link);

	public static string Welcome(string name, string userName, string password, string? baseUrl) =>
		Layout("Tu usuario de Quorum",
			$"<p>Hola {E(name)},</p><p>Tu usuario es <b>{E(userName)}</b> y tu contraseña inicial es <b>{E(password)}</b>.</p><p>Al ingresar te vamos a pedir que la cambies.</p>",
			string.IsNullOrWhiteSpace(baseUrl) ? null : "Ingresar a Quorum", baseUrl);

	/// <summary>Generic notice (used by the modules' mail notifications).</summary>
	public static string Notification(string title, string? body, string? link) =>
		Layout(title, $"<p>{E(body)}</p>", string.IsNullOrWhiteSpace(link) ? null : "Ver en Quorum", link);
}
