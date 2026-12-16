using Quorum.Contracts.Comun;
using Quorum.Contracts.Notificaciones;
using Quorum.Model.Comunicacion;
using Quorum.Model.Seguridad;
using Quorum.Services.Sistema;

namespace Quorum.Services.Notificaciones;

/// <summary>Aviso a enviar a uno o más usuarios.</summary>
public sealed record NotificationMessage(string Kind, string Title, string? Body = null, string? Link = null);

/// <summary>
/// Punto único para avisar a usuarios desde cualquier módulo: guarda la Notification (campana), respeta NotificationPreference (InApp / Email)
/// y avisa al canal de tiempo real (<see cref="INotificationRealtime"/>).
/// </summary>
public interface INotifier
{
	Task NotifyAsync(IEnumerable<Guid> userIds, NotificationMessage message, CancellationToken cancellationToken = default);
	Task NotifyAsync(Guid userId, NotificationMessage message, CancellationToken cancellationToken = default);
}

/// <summary>
/// Gancho de tiempo real (SignalR /hubs/notificaciones). Por defecto no hace nada; el módulo de tiempo real registra su implementación
/// (services.Replace) sin tocar el núcleo.
/// </summary>
public interface INotificationRealtime
{
	Task PublishAsync(IReadOnlyCollection<(Guid UserId, NotificationDto Notification)> notifications, CancellationToken cancellationToken = default);
}

public sealed class NoRealtime : INotificationRealtime
{
	public Task PublishAsync(IReadOnlyCollection<(Guid UserId, NotificationDto Notification)> notifications, CancellationToken cancellationToken = default) => Task.CompletedTask;
}

/// <summary>Campana del usuario actual.</summary>
public interface INotificationService
{
	Task<NotificationSummaryDto> SummaryAsync(Guid userId, int take, CancellationToken cancellationToken = default);
	Task<PagedResult<NotificationDto>> ListAsync(Guid userId, PageQuery query, bool? unreadOnly, CancellationToken cancellationToken = default);
	Task MarkReadAsync(Guid userId, Guid notificationId, CancellationToken cancellationToken = default);
	Task MarkAllReadAsync(Guid userId, CancellationToken cancellationToken = default);
}

public sealed class NotificationService(QuorumDbContext db, IMailQueue mail, INotificationRealtime realtime, TimeProvider clock) : INotifier, INotificationService
{
	public Task NotifyAsync(Guid userId, NotificationMessage message, CancellationToken cancellationToken = default) =>
		NotifyAsync([userId], message, cancellationToken);

	public async Task NotifyAsync(IEnumerable<Guid> userIds, NotificationMessage message, CancellationToken cancellationToken = default)
	{
		var ids = userIds.Distinct().ToList();
		if (ids.Count == 0)
			return;
		var prefs = await db.Set<NotificationPreference>().AsNoTracking()
			.Where(p => ids.Contains(p.UserId) && p.Kind == message.Kind)
			.ToDictionaryAsync(p => p.UserId, cancellationToken);
		var users = await db.Set<User>().AsNoTracking().Where(u => ids.Contains(u.Id) && u.IsActive).Select(u => new { u.Id, u.Email }).ToListAsync(cancellationToken);

		var created = new List<(Guid, NotificationDto)>();
		foreach (var user in users)
		{
			var pref = prefs.GetValueOrDefault(user.Id);
			if (pref?.InApp ?? true)
			{
				var n = new Notification { UserId = user.Id, Kind = message.Kind, Title = message.Title, Body = message.Body, Link = message.Link, CreatedAt = clock.GetUtcNow() };
				db.Set<Notification>().Add(n);
				created.Add((user.Id, ToDto(n)));
			}
			if (pref?.Email == true && !string.IsNullOrWhiteSpace(user.Email))
				await mail.EnqueueAsync(user.Email, "Quorum: " + message.Title, MailTemplates.Notification(message.Title, message.Body, message.Link), message.Kind, cancellationToken: cancellationToken);
		}
		await db.SaveChangesAsync(cancellationToken);
		if (created.Count > 0)
			await realtime.PublishAsync(created, cancellationToken);
	}

	public async Task<NotificationSummaryDto> SummaryAsync(Guid userId, int take, CancellationToken cancellationToken = default)
	{
		var mine = db.Set<Notification>().AsNoTracking().Where(n => n.UserId == userId);
		var unread = await mine.CountAsync(n => !n.IsRead, cancellationToken);
		var latest = await mine.OrderByDescending(n => n.CreatedAt).Take(Math.Clamp(take, 1, 50))
			.Select(n => new NotificationDto(n.Id, n.Kind, n.Title, n.Body, n.Link, n.IsRead, n.CreatedAt)).ToListAsync(cancellationToken);
		return new NotificationSummaryDto(unread, latest);
	}

	public async Task<PagedResult<NotificationDto>> ListAsync(Guid userId, PageQuery query, bool? unreadOnly, CancellationToken cancellationToken = default)
	{
		var mine = db.Set<Notification>().AsNoTracking().Where(n => n.UserId == userId);
		if (unreadOnly == true)
			mine = mine.Where(n => !n.IsRead);
		return await mine.OrderByDescending(n => n.CreatedAt)
			.Select(n => new NotificationDto(n.Id, n.Kind, n.Title, n.Body, n.Link, n.IsRead, n.CreatedAt))
			.ToPagedResultAsync(query, cancellationToken);
	}

	public async Task MarkReadAsync(Guid userId, Guid notificationId, CancellationToken cancellationToken = default)
	{
		var n = await db.Set<Notification>().FirstOrDefaultAsync(x => x.Id == notificationId && x.UserId == userId, cancellationToken) ?? throw new NotFoundException();
		if (n.IsRead)
			return;
		n.IsRead = true;
		n.ReadAt = clock.GetUtcNow();
		await db.SaveChangesAsync(cancellationToken);
	}

	public async Task MarkAllReadAsync(Guid userId, CancellationToken cancellationToken = default)
	{
		var now = clock.GetUtcNow();
		await db.Set<Notification>().Where(n => n.UserId == userId && !n.IsRead)
			.ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true).SetProperty(n => n.ReadAt, now), cancellationToken);
	}

	private static NotificationDto ToDto(Notification n) => new(n.Id, n.Kind, n.Title, n.Body, n.Link, n.IsRead, n.CreatedAt);
}
