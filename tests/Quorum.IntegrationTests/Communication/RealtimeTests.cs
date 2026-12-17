using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.WebSockets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Quorum.Contracts.Communication;
using Quorum.Contracts.Notifications;
using Quorum.Contracts.Security;
using Quorum.IntegrationTests.Infrastructure;
using Quorum.Model.Communication;
using Quorum.Services.Communication.Realtime;
using Quorum.Testing;

namespace Quorum.IntegrationTests.Communication;

/// <summary>
/// Maps the hub the way Program.cs will (app.MapQuorumCommunication()) for these tests, while Program.cs does not call it yet. The call is
/// idempotent, so once Program.cs maps it this filter does nothing.
/// </summary>
public sealed class MapHubForTestsStartupFilter : IStartupFilter
{
	public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
	{
		next(app);
		// After Program.cs configured the pipeline, its route builder (the WebApplication) is left in the properties.
		if (app.Properties.TryGetValue("__EndpointRouteBuilder", out var builder) && builder is IEndpointRouteBuilder endpoints)
			endpoints.MapQuorumCommunication();
		else
			throw new InvalidOperationException("No route builder to map the hub for the tests.");
	};
}

/// <summary>Same database and clock as the collection API, plus the hub endpoint.</summary>
public sealed class RealtimeFixture : IAsyncLifetime
{
	public WebApplicationFactory<Program> Factory { get; private set; } = null!;

	public Task InitializeAsync() => Task.CompletedTask;

	public void Ensure(QuorumApiFactory api)
	{
		Factory ??= api.StartDerived(b => b.ConfigureTestServices(s => s.AddTransient<IStartupFilter, MapHubForTestsStartupFilter>()));
	}

	public async Task DisposeAsync()
	{
		if (Factory is not null)
			await Factory.DisposeAsync();
	}
}

[Collection(ApiCollection.Name)]
public class RealtimeTests(ApiFixture fixture, RealtimeFixture realtime) : IClassFixture<RealtimeFixture>, IDisposable
{
	private readonly QuorumApiFactory _api = fixture.Api;
	private readonly RealtimeFixture _realtime = realtime;
	private readonly List<IAsyncDisposable> _connections = [];

	private WebApplicationFactory<Program> Factory
	{
		get
		{
			_realtime.Ensure(_api);
			return _realtime.Factory;
		}
	}

	private HttpClient ClientFor(WallUser user)
	{
		var client = Factory.CreateClient();
		client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", user.AccessToken);
		return client;
	}

	/// <summary>Connects to the hub like the browser (WebSocket, token in the query string) and records every invocation.</summary>
	private async Task<(HubSocketConnection Connection, ConcurrentQueue<HubMessage> Received, Task Loop)> ConnectAsync(string? token)
	{
		var socketClient = Factory.Server.CreateWebSocketClient();
		var uri = new Uri(Factory.Server.BaseAddress, RealtimeHub.Path.TrimStart('/') + (token is null ? string.Empty : "?access_token=" + Uri.EscapeDataString(token)));
		var socket = await socketClient.ConnectAsync(new UriBuilder(uri) { Scheme = "ws" }.Uri, CancellationToken.None);
		var connection = new HubSocketConnection(socket);
		await connection.HandshakeAsync(CancellationToken.None);
		var received = new ConcurrentQueue<HubMessage>();
		var loop = connection.RunAsync(m =>
		{
			received.Enqueue(m);
			return Task.CompletedTask;
		}, CancellationToken.None);
		_connections.Add(connection);
		return (connection, received, loop);
	}

	private static async Task<HubMessage> WaitForAsync(ConcurrentQueue<HubMessage> received, Func<HubMessage, bool> match)
	{
		var until = DateTime.UtcNow.AddSeconds(10);
		while (DateTime.UtcNow < until)
		{
			var found = received.FirstOrDefault(match);
			if (found is not null)
				return found;
			await Task.Delay(50);
		}
		throw new TimeoutException("The hub did not push the expected message.");
	}

	[Fact]
	public async Task Hub_rejects_connections_without_token()
	{
		var ex = await Assert.ThrowsAnyAsync<Exception>(() => ConnectAsync(null));
		Assert.Contains("401", ex.Message);
	}

	[Fact]
	public async Task Hub_pushes_notifications_and_wall_events_of_the_open_channel()
	{
		var author = await WallTestKit.UserAsync(_api, QuorumPermissions.Roles.ProjectManager);
		var listener = await WallTestKit.UserAsync(_api);
		var outsider = await WallTestKit.UserAsync(_api);
		var team = await _api.WithDbAsync(db => TestData.TeamAsync(db, author.Person!.Id, listener.Person!.Id));
		var channel = (await ClientFor(author).GetFromJsonAsync<ChannelDto>($"/api/communication/channels/team/{team.Id}"))!;

		var (connection, received, _) = await ConnectAsync(listener.AccessToken);
		await connection.InvokeAsync(RealtimeHub.JoinChannel, channel.Id);
		var (outsiderConnection, outsiderReceived, _) = await ConnectAsync(outsider.AccessToken);
		// Not visible: the server refuses to add the outsider to the channel group.
		await outsiderConnection.InvokeAsync(RealtimeHub.JoinChannel, channel.Id);
		await Task.Delay(300);

		var post = await WallTestKit.PostAsync(ClientFor(author), channel.Id, $"Hola @{listener.User.UserName}");

		var created = await WaitForAsync(received, m => m.Target == RealtimeHub.PostCreated);
		Assert.Equal(post.Id, HubProtocol.Argument<WallEvent>(created)!.PostId);
		var notification = await WaitForAsync(received, m => m.Target == RealtimeHub.Notification);
		var dto = HubProtocol.Argument<NotificationDto>(notification)!;
		Assert.Equal(WallNotificationKinds.Mention, dto.Kind);
		Assert.Equal(WallRoutes.Post(channel.Id, post.Id), dto.Link);

		await ClientFor(author).PostAsJsonAsync($"/api/communication/posts/{post.Id}/comments", new CreateCommentRequest { Body = "Comentario" });
		await WaitForAsync(received, m => m.Target == RealtimeHub.CommentsChanged);

		// The outsider only learns that "something happened" in a channel id, never the content.
		await WaitForAsync(outsiderReceived, m => m.Target == RealtimeHub.ChannelActivity);
		Assert.DoesNotContain(outsiderReceived, m => m.Target == RealtimeHub.PostCreated || m.Target == RealtimeHub.CommentsChanged);
	}

	[Fact]
	public async Task The_access_token_is_moved_to_the_header_and_removed_from_the_query()
	{
		var context = new Microsoft.AspNetCore.Http.DefaultHttpContext();
		context.Request.Path = RealtimeHub.Path;
		context.Request.QueryString = new Microsoft.AspNetCore.Http.QueryString("?id=abc&access_token=secreto");
		HubAccessTokenStartupFilter.MoveAccessToken(context.Request);
		Assert.Equal("Bearer secreto", context.Request.Headers.Authorization.ToString());
		Assert.Equal("?id=abc", context.Request.QueryString.Value);

		var other = new Microsoft.AspNetCore.Http.DefaultHttpContext();
		other.Request.Path = "/api/communication/channels";
		other.Request.QueryString = new Microsoft.AspNetCore.Http.QueryString("?access_token=secreto");
		HubAccessTokenStartupFilter.MoveAccessToken(other.Request);
		Assert.True(string.IsNullOrEmpty(other.Request.Headers.Authorization));
		await Task.CompletedTask;
	}

	public void Dispose()
	{
		WallTestKit.RemoveTeamChannelsAsync(_api).GetAwaiter().GetResult();
		foreach (var connection in _connections)
			connection.DisposeAsync().AsTask().GetAwaiter().GetResult();
		GC.SuppressFinalize(this);
	}
}
