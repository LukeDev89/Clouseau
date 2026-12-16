using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace Quorum.Contracts.Communication;

/// <summary>Real time hub (SignalR, JSON protocol): path, server events and client methods.</summary>
public static class RealtimeHub
{
	/// <summary>Hub path. WebSockets send the JWT in the <c>access_token</c> query string parameter.</summary>
	public const string Path = "/hubs/notifications";

	/// <summary>Server to client: new notification for the bell (argument: NotificationDto).</summary>
	public const string Notification = "notification";

	/// <summary>Server to client, to the users that joined the channel (argument: <see cref="WallEvent"/>).</summary>
	public const string PostCreated = "postCreated";
	public const string PostChanged = "postChanged";
	public const string PostDeleted = "postDeleted";
	public const string CommentsChanged = "commentsChanged";
	public const string ReactionsChanged = "reactionsChanged";

	/// <summary>Server to every connected user: something was published in a channel (argument: <see cref="WallEvent"/>, no content).</summary>
	public const string ChannelActivity = "channelActivity";

	/// <summary>Client to server: follow / stop following a channel (argument: channel id). The server checks the visibility.</summary>
	public const string JoinChannel = "JoinChannel";
	public const string LeaveChannel = "LeaveChannel";
}

/// <summary>Payload of the wall events: only ids; the client reads the content through the API (with its visibility rules).</summary>
public sealed record WallEvent(Guid ChannelId, Guid? PostId = null, Guid? CommentId = null);

/// <summary>Message received from the hub.</summary>
public sealed record HubMessage(int Type, string? Target, IReadOnlyList<JsonElement> Arguments, string? Error);

/// <summary>
/// Minimal SignalR JSON hub protocol (version 1) over a raw WebSocket, without negotiation: handshake, invocations without result,
/// pings and close. Used by the web (browser WebSocket through ClientWebSocket) and by the integration tests.
/// </summary>
public static class HubProtocol
{
	public const char RecordSeparator = '\u001e';
	public const int InvocationType = 1;
	public const int PingType = 6;
	public const int CloseType = 7;

	public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

	public static string Handshake => "{\"protocol\":\"json\",\"version\":1}" + RecordSeparator;

	public static string Ping => "{\"type\":6}" + RecordSeparator;

	public static string Invocation(string target, params object?[] arguments) =>
		JsonSerializer.Serialize(new { type = InvocationType, target, arguments }, Json) + RecordSeparator;

	/// <summary>Takes the complete records out of <paramref name="buffer"/> (what remains is an incomplete record).</summary>
	public static IReadOnlyList<string> TakeRecords(StringBuilder buffer)
	{
		var records = new List<string>();
		var text = buffer.ToString();
		var start = 0;
		int index;
		while ((index = text.IndexOf(RecordSeparator, start)) >= 0)
		{
			records.Add(text[start..index]);
			start = index + 1;
		}
		buffer.Clear().Append(text[start..]);
		return records;
	}

	/// <summary>Parses a record. The handshake response (<c>{}</c> or <c>{"error":...}</c>) comes as Type 0.</summary>
	public static HubMessage Parse(string record)
	{
		using var doc = JsonDocument.Parse(record);
		var root = doc.RootElement;
		var type = root.TryGetProperty("type", out var t) && t.ValueKind == JsonValueKind.Number ? t.GetInt32() : 0;
		var target = root.TryGetProperty("target", out var tg) && tg.ValueKind == JsonValueKind.String ? tg.GetString() : null;
		var error = root.TryGetProperty("error", out var e) && e.ValueKind == JsonValueKind.String ? e.GetString() : null;
		var arguments = root.TryGetProperty("arguments", out var a) && a.ValueKind == JsonValueKind.Array
			? a.EnumerateArray().Select(x => x.Clone()).ToList()
			: [];
		return new HubMessage(type, target, arguments, error);
	}

	public static T? Argument<T>(HubMessage message, int index = 0) =>
		message.Arguments.Count > index ? message.Arguments[index].Deserialize<T>(Json) : default;
}

/// <summary>
/// Connection to the hub over an open WebSocket: sends the handshake, keeps it alive with pings and hands every invocation to
/// <see cref="RunAsync"/>'s callback until the socket closes.
/// </summary>
public sealed class HubSocketConnection(WebSocket socket) : IAsyncDisposable
{
	private static readonly TimeSpan PingInterval = TimeSpan.FromSeconds(15);
	private readonly SemaphoreSlim _sendLock = new(1, 1);

	public WebSocket Socket { get; } = socket;

	/// <summary>Sends the handshake and waits for the answer. Throws if the server rejects it.</summary>
	public async Task HandshakeAsync(CancellationToken cancellationToken)
	{
		await SendRawAsync(HubProtocol.Handshake, cancellationToken);
		var buffer = new StringBuilder();
		while (true)
		{
			var records = await ReceiveRecordsAsync(buffer, cancellationToken) ?? throw new WebSocketException("The hub closed the connection during the handshake.");
			if (records.Count == 0)
				continue;
			var answer = HubProtocol.Parse(records[0]);
			if (answer.Error is not null)
				throw new WebSocketException("Hub handshake rejected: " + answer.Error);
			_pending = records.Skip(1).ToList();
			_buffer = buffer;
			return;
		}
	}

	private List<string> _pending = [];
	private StringBuilder _buffer = new();

	public Task InvokeAsync(string target, object? argument, CancellationToken cancellationToken = default) =>
		SendRawAsync(HubProtocol.Invocation(target, argument), cancellationToken);

	/// <summary>Reads until the connection closes; invocations go to <paramref name="onInvocation"/>.</summary>
	public async Task RunAsync(Func<HubMessage, Task> onInvocation, CancellationToken cancellationToken)
	{
		using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		var pinger = PingLoopAsync(cts.Token);
		try
		{
			foreach (var record in _pending)
				await DispatchAsync(record, onInvocation);
			_pending = [];
			while (!cancellationToken.IsCancellationRequested)
			{
				var records = await ReceiveRecordsAsync(_buffer, cancellationToken);
				if (records is null)
					return;
				foreach (var record in records)
				{
					if (!await DispatchAsync(record, onInvocation))
						return;
				}
			}
		}
		finally
		{
			await cts.CancelAsync();
			try
			{
				await pinger;
			}
			catch (OperationCanceledException)
			{
				// Expected when the connection ends.
			}
		}
	}

	private static async Task<bool> DispatchAsync(string record, Func<HubMessage, Task> onInvocation)
	{
		if (string.IsNullOrWhiteSpace(record))
			return true;
		var message = HubProtocol.Parse(record);
		if (message.Type == HubProtocol.CloseType)
			return false;
		if (message.Type == HubProtocol.InvocationType)
			await onInvocation(message);
		return true;
	}

	private async Task PingLoopAsync(CancellationToken cancellationToken)
	{
		using var timer = new PeriodicTimer(PingInterval);
		while (await timer.WaitForNextTickAsync(cancellationToken))
		{
			if (Socket.State != WebSocketState.Open)
				return;
			await SendRawAsync(HubProtocol.Ping, cancellationToken);
		}
	}

	private async Task SendRawAsync(string text, CancellationToken cancellationToken)
	{
		var bytes = Encoding.UTF8.GetBytes(text);
		await _sendLock.WaitAsync(cancellationToken);
		try
		{
			await Socket.SendAsync(bytes, WebSocketMessageType.Text, true, cancellationToken);
		}
		finally
		{
			_sendLock.Release();
		}
	}

	/// <summary>Next complete records, or null when the socket closed.</summary>
	private async Task<IReadOnlyList<string>?> ReceiveRecordsAsync(StringBuilder buffer, CancellationToken cancellationToken)
	{
		var chunk = new byte[8192];
		using var message = new MemoryStream();
		while (true)
		{
			var result = await Socket.ReceiveAsync(chunk, cancellationToken);
			if (result.MessageType == WebSocketMessageType.Close)
				return null;
			await message.WriteAsync(chunk.AsMemory(0, result.Count), cancellationToken);
			if (result.EndOfMessage)
				break;
		}
		buffer.Append(Encoding.UTF8.GetString(message.GetBuffer(), 0, (int)message.Length));
		return HubProtocol.TakeRecords(buffer);
	}

	public async ValueTask DisposeAsync()
	{
		try
		{
			if (Socket.State == WebSocketState.Open)
			{
				using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
				await Socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, cts.Token);
			}
		}
		catch (Exception ex) when (ex is WebSocketException or OperationCanceledException or ObjectDisposedException)
		{
			// Already closed.
		}
		Socket.Dispose();
		_sendLock.Dispose();
	}
}
