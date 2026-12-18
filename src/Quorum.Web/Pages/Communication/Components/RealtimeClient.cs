using System.IdentityModel.Tokens.Jwt;
using System.Net.WebSockets;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Quorum.Contracts.Communication;
using Quorum.Contracts.Notifications;
using Quorum.Web.Services;

namespace Quorum.Web.Pages.Communication.Components;

/// <summary>
/// Real time connection of the web (hub /hubs/notifications over the browser WebSocket, SignalR JSON protocol without negotiation).
/// Reconnects by itself with a growing wait (1, 2, 5, 10, 30 s) and joins again the channels that were open. Without connection
/// nothing breaks: the bell keeps polling and the wall reloads on demand.
/// <para>
/// Events: <see cref="NotificationReceived"/> (for the bell), <see cref="WallEventReceived"/> (posts, comments and reactions of the
/// joined channels plus the activity signal of any channel) and <see cref="ConnectionChanged"/>.
/// </para>
/// One instance per app: registered as singleton by <see cref="WallWebServiceCollectionExtensions.AddQuorumCommunicationWeb"/>; while
/// Program.cs does not call it, <see cref="Get"/> creates a shared instance.
/// </summary>
public sealed class RealtimeClient(AuthSession session, NavigationManager navigation) : IAsyncDisposable
{
	private static readonly TimeSpan[] Backoff = [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(30)];
	private static readonly Lock SharedLock = new();
	private static RealtimeClient? _shared;

	private readonly Lock _lock = new();
	private readonly HashSet<Guid> _channels = [];
	private CancellationTokenSource? _cts;
	private Task? _loop;
	private HubSocketConnection? _connection;
	private string? _userId;

	/// <summary>New notification for the current user (the bell can refresh or show it).</summary>
	public event Action<NotificationDto>? NotificationReceived;

	/// <summary>Wall event: (event name of <see cref="RealtimeHub"/>, payload).</summary>
	public event Action<string, WallEvent>? WallEventReceived;

	public event Action<bool>? ConnectionChanged;

	public bool IsConnected => _connection is not null;

	/// <summary>The registered instance or the shared one.</summary>
	public static RealtimeClient Get(IServiceProvider services)
	{
		if (services.GetService<RealtimeClient>() is { } registered)
			return registered;
		lock (SharedLock)
			return _shared ??= new RealtimeClient(services.GetRequiredService<AuthSession>(), services.GetRequiredService<NavigationManager>());
	}

	/// <summary>Starts the connection if it is not running (or restarts it if the signed-in user changed).</summary>
	public async Task EnsureStartedAsync()
	{
		var userId = UserOf(await session.GetValidTokenAsync());
		if (userId is null)
			return;
		lock (_lock)
		{
			if (_loop is not null && !_loop.IsCompleted && _userId == userId)
				return;
			_cts?.Cancel();
			_userId = userId;
			_cts = new CancellationTokenSource();
			var token = _cts.Token;
			_loop = Task.Run(() => RunAsync(token), token);
		}
	}

	public async Task JoinChannelAsync(Guid channelId)
	{
		lock (_lock)
		{
			if (!_channels.Add(channelId))
				return;
		}
		await SendAsync(RealtimeHub.JoinChannel, channelId);
	}

	public async Task LeaveChannelAsync(Guid channelId)
	{
		lock (_lock)
		{
			if (!_channels.Remove(channelId))
				return;
		}
		await SendAsync(RealtimeHub.LeaveChannel, channelId);
	}

	private async Task SendAsync(string target, Guid channelId)
	{
		if (_connection is not { } connection)
			return;
		try
		{
			await connection.InvokeAsync(target, channelId, CancellationToken.None);
		}
		catch (Exception ex) when (ex is WebSocketException or InvalidOperationException or ObjectDisposedException or OperationCanceledException)
		{
			// The reconnection joins the channels again.
		}
	}

	private async Task RunAsync(CancellationToken cancellationToken)
	{
		var attempt = 0;
		while (!cancellationToken.IsCancellationRequested)
		{
			try
			{
				var token = await session.GetValidTokenAsync();
				if (token is null || UserOf(token) != _userId)
					return;
				var socket = new ClientWebSocket();
				await socket.ConnectAsync(HubUri(token), cancellationToken);
				await using var connection = new HubSocketConnection(socket);
				await connection.HandshakeAsync(cancellationToken);
				_connection = connection;
				attempt = 0;
				ConnectionChanged?.Invoke(true);
				Guid[] channels;
				lock (_lock)
					channels = [.. _channels];
				foreach (var channel in channels)
					await connection.InvokeAsync(RealtimeHub.JoinChannel, channel, cancellationToken);
				await connection.RunAsync(DispatchAsync, cancellationToken);
			}
			catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
			{
				return;
			}
			catch (Exception ex) when (ex is WebSocketException or InvalidOperationException or System.Text.Json.JsonException or HttpRequestException)
			{
				// Server down, network lost or session closed: retry with a growing wait.
			}
			finally
			{
				if (_connection is not null)
				{
					_connection = null;
					ConnectionChanged?.Invoke(false);
				}
			}
			try
			{
				await Task.Delay(Backoff[Math.Min(attempt++, Backoff.Length - 1)], cancellationToken);
			}
			catch (OperationCanceledException)
			{
				return;
			}
		}
	}

	private Task DispatchAsync(HubMessage message)
	{
		switch (message.Target)
		{
			case RealtimeHub.Notification when HubProtocol.Argument<NotificationDto>(message) is { } notification:
				NotificationReceived?.Invoke(notification);
				break;
			case RealtimeHub.PostCreated or RealtimeHub.PostChanged or RealtimeHub.PostDeleted or RealtimeHub.CommentsChanged
				or RealtimeHub.ReactionsChanged or RealtimeHub.ChannelActivity when HubProtocol.Argument<WallEvent>(message) is { } wallEvent:
				WallEventReceived?.Invoke(message.Target, wallEvent);
				break;
		}
		return Task.CompletedTask;
	}

	private Uri HubUri(string token)
	{
		var builder = new UriBuilder(new Uri(new Uri(navigation.BaseUri), RealtimeHub.Path.TrimStart('/')))
		{
			Query = "access_token=" + Uri.EscapeDataString(token),
		};
		builder.Scheme = builder.Scheme == Uri.UriSchemeHttps ? "wss" : "ws";
		return builder.Uri;
	}

	private static string? UserOf(string? token)
	{
		if (string.IsNullOrEmpty(token))
			return null;
		try
		{
			return new JwtSecurityTokenHandler().ReadJwtToken(token).Subject;
		}
		catch (ArgumentException)
		{
			return null;
		}
	}

	public async ValueTask DisposeAsync()
	{
		if (_cts is not null)
		{
			await _cts.CancelAsync();
			_cts.Dispose();
		}
	}
}

public static class WallWebServiceCollectionExtensions
{
	/// <summary>Web services of the wall (call it from Quorum.Web/Program.cs: builder.Services.AddQuorumCommunicationWeb()).</summary>
	public static IServiceCollection AddQuorumCommunicationWeb(this IServiceCollection services)
	{
		services.AddSingleton<RealtimeClient>();
		return services;
	}
}
