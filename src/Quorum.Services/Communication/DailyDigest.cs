using System.Net;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Quorum.Contracts.Communication;
using Quorum.Model.Communication;
using Quorum.Model.Security;
using Quorum.Model.Settings;
using Quorum.Services.Security;
using Quorum.Services.Settings;

namespace Quorum.Services.Communication;

/// <summary>
/// Optional daily e-mail with the unread mentions and announcements (preference <see cref="WallNotificationKinds.DailyDigest"/>). It is sent
/// once per local day (company time zone) from <c>Communication:DigestHour</c> (8 by default).
/// </summary>
public interface IDailyDigestService
{
	/// <summary>Sends the digests that are due now. Returns how many e-mails were queued.</summary>
	Task<int> SendDueAsync(CancellationToken cancellationToken = default);
}

/// <summary>Pure schedule rules of the digest (unit tested).</summary>
public static class DigestSchedule
{
	/// <summary>Due when the local hour reached <paramref name="hour"/> and nothing was sent yet on this local day.</summary>
	public static bool IsDue(DateTimeOffset localNow, int hour, DateTimeOffset? lastSentLocal) =>
		localNow.Hour >= hour && (lastSentLocal is null || DateOnly.FromDateTime(lastSentLocal.Value.DateTime) < DateOnly.FromDateTime(localNow.DateTime));

	public static TimeZoneInfo TimeZone(string? id)
	{
		if (!string.IsNullOrWhiteSpace(id))
		{
			try
			{
				return TimeZoneInfo.FindSystemTimeZoneById(id);
			}
			catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
			{
				// Unknown zone: UTC.
			}
		}
		return TimeZoneInfo.Utc;
	}
}

public sealed class DailyDigestService(
	QuorumDbContext db,
	IWallAccess access,
	IMailQueue mail,
	IOptions<SecurityOptions> security,
	IConfiguration configuration,
	TimeProvider clock,
	ILogger<DailyDigestService> logger) : IDailyDigestService
{
	public async Task<int> SendDueAsync(CancellationToken cancellationToken = default)
	{
		var now = clock.GetUtcNow();
		var zone = DigestSchedule.TimeZone(await db.Set<CompanyProfile>().AsNoTracking().Select(c => c.Timezone).FirstOrDefaultAsync(cancellationToken));
		var localNow = TimeZoneInfo.ConvertTime(now, zone);
		var hour = Math.Clamp(configuration.GetValue("Communication:DigestHour", 8), 0, 23);
		if (localNow.Hour < hour)
			return 0;

		var subscribers = await db.Set<NotificationPreference>().AsNoTracking()
			.Where(p => p.Kind == WallNotificationKinds.DailyDigest && p.Email && p.User.IsActive && p.User.Email != null && p.User.Email != "")
			.Select(p => new { p.UserId, p.User.Email, p.User.DisplayName }).ToListAsync(cancellationToken);
		var sent = 0;
		foreach (var user in subscribers)
		{
			var state = await db.Set<NotificationDigestState>().FirstOrDefaultAsync(s => s.UserId == user.UserId, cancellationToken);
			if (!DigestSchedule.IsDue(localNow, hour, state is null ? null : TimeZoneInfo.ConvertTime(state.LastSentAt, zone)))
				continue;
			var since = state?.LastSentAt ?? now.AddDays(-1);
			var html = await BuildAsync(user.UserId, user.DisplayName, since, cancellationToken);
			if (html is not null)
			{
				await mail.EnqueueAsync(user.Email!, "Quorum: tu resumen del muro", html, WallNotificationKinds.DailyDigest, cancellationToken: cancellationToken);
				sent++;
			}
			if (state is null)
				db.Add(new NotificationDigestState { UserId = user.UserId, LastSentAt = now });
			else
				state.LastSentAt = now;
			await db.SaveChangesAsync(cancellationToken);
		}
		if (sent > 0)
			logger.LogInformation("Daily digest: {Count} e-mails queued", sent);
		return sent;
	}

	/// <summary>Digest HTML, or null when there is nothing unread.</summary>
	private async Task<string?> BuildAsync(Guid userId, string name, DateTimeOffset since, CancellationToken cancellationToken)
	{
		var viewer = await access.ForUserAsync(userId, cancellationToken);
		if (viewer is null)
			return null;
		var mentions = await db.Set<Notification>().AsNoTracking()
			.Where(n => n.UserId == userId && n.Kind == WallNotificationKinds.Mention && !n.IsRead && n.CreatedAt > since)
			.OrderByDescending(n => n.CreatedAt).Take(20).Select(n => new { n.Title, n.Body, n.Link }).ToListAsync(cancellationToken);
		var visible = access.VisibleChannels(viewer).Where(c => !c.IsArchived).Select(c => c.Id);
		var announcements = await db.Set<Post>().AsNoTracking()
			.Where(p => p.IsAnnouncement && p.DeletedAt == null && p.AuthorUserId != userId && p.CreatedAt > since && visible.Contains(p.ChannelId))
			.Where(p => !db.Set<ChannelReadState>().Any(r => r.ChannelId == p.ChannelId && r.UserId == userId && r.LastReadAt >= p.CreatedAt))
			.OrderByDescending(p => p.CreatedAt).Take(20)
			.Select(p => new { p.Id, p.ChannelId, p.Title, p.Body, Author = p.AuthorUser.DisplayName }).ToListAsync(cancellationToken);
		if (mentions.Count == 0 && announcements.Count == 0)
			return null;

		var baseUrl = security.Value.PublicBaseUrl?.TrimEnd('/') ?? string.Empty;
		static string E(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);
		var body = new StringBuilder();
		body.Append("<p>Hola ").Append(E(name)).Append(", esto quedó sin leer en el muro:</p>");
		if (mentions.Count > 0)
		{
			body.Append("<h2 style=\"font-size:16px;margin:24px 0 8px\">Menciones</h2><ul style=\"padding-left:18px\">");
			foreach (var m in mentions)
				body.Append("<li style=\"margin-bottom:8px\">").Append(Link(baseUrl, m.Link, m.Title)).Append("<br><span style=\"color:#6b7280\">").Append(E(m.Body)).Append("</span></li>");
			body.Append("</ul>");
		}
		if (announcements.Count > 0)
		{
			body.Append("<h2 style=\"font-size:16px;margin:24px 0 8px\">Anuncios</h2><ul style=\"padding-left:18px\">");
			foreach (var a in announcements)
			{
				var title = a.Title ?? SafeMarkdown.ToPlainText(a.Body, 80);
				body.Append("<li style=\"margin-bottom:8px\">").Append(Link(baseUrl, WallRoutes.Post(a.ChannelId, a.Id), title))
					.Append("<br><span style=\"color:#6b7280\">").Append(E(a.Author)).Append(": ").Append(E(SafeMarkdown.ToPlainText(a.Body, 160))).Append("</span></li>");
			}
			body.Append("</ul>");
		}
		body.Append("<p style=\"color:#6b7280;font-size:13px\">Podés apagar este resumen en Mi perfil &gt; Notificaciones.</p>");
		return MailTemplates.Layout("Tu resumen del muro", body.ToString(), string.IsNullOrEmpty(baseUrl) ? null : "Abrir el muro", string.IsNullOrEmpty(baseUrl) ? null : baseUrl + WallRoutes.Wall);

		static string Link(string baseUrl, string? link, string text) =>
			string.IsNullOrEmpty(baseUrl) || string.IsNullOrEmpty(link)
				? "<b>" + WebUtility.HtmlEncode(text) + "</b>"
				: $"<a href=\"{WebUtility.HtmlEncode(baseUrl + link)}\" style=\"color:#2563eb;font-weight:600\">{WebUtility.HtmlEncode(text)}</a>";
	}
}

/// <summary>Runs the daily digest every <c>Communication:DigestIntervalMinutes</c> (15). <c>Communication:DigestEnabled=false</c> turns it off.</summary>
public sealed class DailyDigestWorker(IServiceScopeFactory scopes, IConfiguration configuration, ILogger<DailyDigestWorker> logger) : BackgroundService
{
	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		if (!configuration.GetValue("Communication:DigestEnabled", true))
			return;
		using var timer = new PeriodicTimer(TimeSpan.FromMinutes(Math.Max(1, configuration.GetValue("Communication:DigestIntervalMinutes", 15))));
		while (await timer.WaitForNextTickAsync(stoppingToken))
		{
			try
			{
				await using var scope = scopes.CreateAsyncScope();
				await scope.ServiceProvider.GetRequiredService<IDailyDigestService>().SendDueAsync(stoppingToken);
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				logger.LogWarning(ex, "Daily digest run failed");
			}
		}
	}
}
