using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using Quorum.Contracts.Communication;
using Quorum.Contracts.Errors;

namespace Quorum.Services.Communication.Realtime;

/// <summary>
/// Real time hub (/hubs/notifications). Each connection joins the group of its user (notifications of the bell) and, on request, the
/// groups of the channels it opens (new posts, comments and reactions) after checking that the user can see them.
/// </summary>
[Authorize]
public sealed class NotificationsHub(IWallAccess access, ILogger<NotificationsHub> logger) : Hub
{
	public static string UserGroup(Guid userId) => "user:" + userId.ToString("N");

	public static string ChannelGroup(Guid channelId) => "channel:" + channelId.ToString("N");

	public override async Task OnConnectedAsync()
	{
		if (UserId(Context.User) is { } userId)
			await Groups.AddToGroupAsync(Context.ConnectionId, UserGroup(userId));
		await base.OnConnectedAsync();
	}

	/// <summary>Follows a channel the user can see. Errors carry the stable code (ErrorCodes): the web translates it.</summary>
	public async Task JoinChannel(Guid channelId)
	{
		var userId = UserId(Context.User) ?? throw new HubException(ErrorCodes.NotAuthenticated);
		var viewer = await access.ForUserAsync(userId, Context.ConnectionAborted) ?? throw new HubException(ErrorCodes.Auth.UserInactive);
		try
		{
			await access.VisibleChannelAsync(viewer, channelId, Context.ConnectionAborted);
		}
		catch (QuorumException ex)
		{
			logger.LogInformation(ex, "User {UserId} cannot follow channel {ChannelId}: {Code}", userId, channelId, ex.Code);
			throw new HubException(ex.Code);
		}
		await Groups.AddToGroupAsync(Context.ConnectionId, ChannelGroup(channelId), Context.ConnectionAborted);
	}

	public Task LeaveChannel(Guid channelId) => Groups.RemoveFromGroupAsync(Context.ConnectionId, ChannelGroup(channelId));

	internal static Guid? UserId(ClaimsPrincipal? user) =>
		Guid.TryParse(user?.FindFirst("sub")?.Value ?? user?.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : null;
}

/// <summary>Pushes wall events to the channel groups and the "something happened in channel X" signal to everyone.</summary>
public interface IWallRealtime
{
	Task PublishAsync(string eventName, WallEvent wallEvent, bool announceActivity = false);
}

public sealed class SignalRWallRealtime(IHubContext<NotificationsHub> hub, ILogger<SignalRWallRealtime> logger) : IWallRealtime
{
	public async Task PublishAsync(string eventName, WallEvent wallEvent, bool announceActivity = false)
	{
		try
		{
			await hub.Clients.Group(NotificationsHub.ChannelGroup(wallEvent.ChannelId)).SendAsync(eventName, wallEvent);
			if (announceActivity)
				await hub.Clients.All.SendAsync(RealtimeHub.ChannelActivity, new WallEvent(wallEvent.ChannelId));
		}
		catch (Exception ex)
		{
			// Real time is best effort: the web falls back to polling.
			logger.LogWarning(ex, "Could not push wall event {Event}", eventName);
		}
	}
}

/// <summary>Replaces the core no-op: every notification saved by INotifier is pushed to the bell of its user.</summary>
public sealed class SignalRNotificationRealtime(IHubContext<NotificationsHub> hub, ILogger<SignalRNotificationRealtime> logger) : Notifications.INotificationRealtime
{
	public async Task PublishAsync(IReadOnlyCollection<(Guid UserId, Contracts.Notifications.NotificationDto Notification)> notifications, CancellationToken cancellationToken = default)
	{
		foreach (var (userId, notification) in notifications)
		{
			try
			{
				await hub.Clients.Group(NotificationsHub.UserGroup(userId)).SendAsync(RealtimeHub.Notification, notification, cancellationToken);
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				logger.LogWarning(ex, "Could not push notification {NotificationId}", notification.Id);
			}
		}
	}
}
