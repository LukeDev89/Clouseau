using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Quorum.Services.Tableros.Providers;

/// <summary>Settings of the Boards module (section <c>Boards</c> of appsettings).</summary>
public sealed class BoardsOptions
{
	public const string SectionName = "Boards";

	/// <summary>Periodic sync on/off.</summary>
	public bool WorkerEnabled { get; set; } = true;

	/// <summary>Minutes between automatic syncs (minimum 1).</summary>
	public int SyncIntervalMinutes { get; set; } = 15;

	/// <summary>Seconds to wait after startup before the first automatic sync.</summary>
	public int StartupDelaySeconds { get; set; } = 60;

	/// <summary>Timeout of each HTTP call to a board.</summary>
	public int HttpTimeoutSeconds { get; set; } = 60;

	/// <summary>Retries of a transient failure (5xx, 408, 429, network).</summary>
	public int MaxRetries { get; set; } = 3;

	/// <summary>Base delay of the exponential backoff, in milliseconds.</summary>
	public int RetryBaseDelayMilliseconds { get; set; } = 500;
}

/// <summary>Names of the HTTP clients (one per provider: no shared default headers).</summary>
public static class BoardHttpClients
{
	public const string AzureDevOps = "Quorum.Boards.AzureDevOps";
	public const string Jira = "Quorum.Boards.Jira";
}

/// <summary>
/// Standard resilience for board calls: retries transient failures (network, timeout, 408, 429, 5xx) with exponential backoff and jitter,
/// honoring Retry-After (at most 30 s). Non idempotent requests are only retried on 429 unless marked with <see cref="Idempotent"/>.
/// </summary>
public sealed class BoardRetryHandler(IOptions<BoardsOptions> options, ILogger<BoardRetryHandler> logger) : DelegatingHandler
{
	public static readonly HttpRequestOptionsKey<bool> Idempotent = new("Quorum.Boards.Idempotent");

	private static readonly TimeSpan MaxRetryAfter = TimeSpan.FromSeconds(30);

	protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
	{
		var settings = options.Value;
		var idempotent = request.Method == HttpMethod.Get || request.Method == HttpMethod.Put || request.Method == HttpMethod.Delete || request.Method == HttpMethod.Head
			|| (request.Options.TryGetValue(Idempotent, out var marked) && marked);
		var attempt = 0;
		while (true)
		{
			HttpResponseMessage? response = null;
			try
			{
				response = await base.SendAsync(request, cancellationToken);
				var retry = attempt < settings.MaxRetries && IsTransient(response.StatusCode, idempotent);
				if (!retry)
					return response;
			}
			catch (Exception ex) when (attempt < settings.MaxRetries && idempotent && IsTransientException(ex, cancellationToken))
			{
				logger.LogWarning(ex, "Board call {Method} {Host} failed; retry {Attempt}", request.Method, request.RequestUri?.Host, attempt + 1);
			}

			var delay = Delay(response, attempt, settings);
			if (response is not null)
			{
				logger.LogWarning("Board call {Method} {Host} answered {Status}; retry {Attempt} in {Delay} ms", request.Method, request.RequestUri?.Host,
					(int)response.StatusCode, attempt + 1, (int)delay.TotalMilliseconds);
				response.Dispose();
			}
			if (delay > TimeSpan.Zero)
				await Task.Delay(delay, cancellationToken);
			attempt++;
		}
	}

	internal static bool IsTransient(HttpStatusCode status, bool idempotent) => status switch
	{
		HttpStatusCode.TooManyRequests => true,
		HttpStatusCode.RequestTimeout or HttpStatusCode.InternalServerError or HttpStatusCode.BadGateway or HttpStatusCode.ServiceUnavailable
			or HttpStatusCode.GatewayTimeout => idempotent,
		_ => false,
	};

	private static bool IsTransientException(Exception ex, CancellationToken cancellationToken) =>
		ex is HttpRequestException || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested);

	private static TimeSpan Delay(HttpResponseMessage? response, int attempt, BoardsOptions settings)
	{
		if (response?.Headers.RetryAfter is { } retryAfter)
		{
			var wait = retryAfter.Delta ?? (retryAfter.Date is { } date ? date - DateTimeOffset.UtcNow : TimeSpan.Zero);
			if (wait > TimeSpan.Zero)
				return wait > MaxRetryAfter ? MaxRetryAfter : wait;
		}
		if (settings.RetryBaseDelayMilliseconds <= 0)
			return TimeSpan.Zero;
		var exponential = settings.RetryBaseDelayMilliseconds * Math.Pow(2, attempt);
		var jitter = Random.Shared.NextDouble() * settings.RetryBaseDelayMilliseconds;
		return TimeSpan.FromMilliseconds(exponential + jitter);
	}
}

/// <summary>
/// Shared HTTP plumbing of the providers: builds each request with its own Authorization header, maps failures to
/// <see cref="BoardProviderException"/> (without the token) and reads JSON.
/// </summary>
public abstract class BoardHttpProvider(IHttpClientFactory httpClients, string clientName, ILogger logger)
{
	protected static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

	/// <summary>Authorization header of the provider.</summary>
	protected abstract AuthenticationHeaderValue Authorization(BoardCredentials credentials);

	protected static string NormalizeBaseUrl(string baseUrl) => baseUrl.Trim().TrimEnd('/');

	protected static AuthenticationHeaderValue Basic(string user, string secret) =>
		new("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes(user + ":" + secret)));

	protected static HttpContent JsonContent(object body, string mediaType = "application/json") =>
		new StringContent(JsonSerializer.Serialize(body, Json), Encoding.UTF8, mediaType);

	/// <summary>Sends and returns the JSON body (null for 204). Throws <see cref="BoardProviderException"/> when the call fails.</summary>
	protected async Task<JsonDocument?> SendAsync(BoardCredentials credentials, HttpMethod method, string url, HttpContent? content, CancellationToken cancellationToken,
		bool idempotent = false, Action<HttpResponseMessage>? onResponse = null)
	{
		using var request = new HttpRequestMessage(method, url) { Content = content };
		request.Headers.Authorization = Authorization(credentials);
		request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
		if (idempotent)
			request.Options.Set(BoardRetryHandler.Idempotent, true);

		HttpResponseMessage response;
		try
		{
			response = await httpClients.CreateClient(clientName).SendAsync(request, cancellationToken);
		}
		catch (HttpRequestException ex)
		{
			logger.LogWarning(ex, "Board {Host} unreachable", request.RequestUri?.Host);
			throw new BoardProviderException(BoardErrorKind.Unreachable, $"No se pudo conectar con {request.RequestUri?.Host}.", inner: ex);
		}
		catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
		{
			throw new BoardProviderException(BoardErrorKind.Unreachable, $"{request.RequestUri?.Host} no respondió a tiempo.", inner: ex);
		}

		using (response)
		{
			onResponse?.Invoke(response);
			var body = response.Content is null ? string.Empty : await response.Content.ReadAsStringAsync(cancellationToken);
			if (!response.IsSuccessStatusCode)
			{
				var status = (int)response.StatusCode;
				logger.LogWarning("Board call {Method} {Path} answered {Status}", method, request.RequestUri?.AbsolutePath, status);
				var detail = RemoteMessage(body);
				var kind = response.StatusCode switch
				{
					HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => BoardErrorKind.Authentication,
					// Azure DevOps answers 203 + login page when the PAT is invalid; this case is handled below.
					HttpStatusCode.NotFound => BoardErrorKind.NotFound,
					_ => BoardErrorKind.Remote,
				};
				throw new BoardProviderException(kind, string.IsNullOrWhiteSpace(detail) ? $"El tablero respondió {status}." : $"El tablero respondió {status}: {detail}", status);
			}
			if (response.StatusCode == HttpStatusCode.NonAuthoritativeInformation || IsHtml(response))
				throw new BoardProviderException(BoardErrorKind.Authentication, "El tablero pidió iniciar sesión: revisá el token.", (int)response.StatusCode);
			if (string.IsNullOrWhiteSpace(body))
				return null;
			try
			{
				return JsonDocument.Parse(body);
			}
			catch (JsonException ex)
			{
				throw new BoardProviderException(BoardErrorKind.Remote, "El tablero devolvió una respuesta que no es JSON.", (int)response.StatusCode, ex);
			}
		}
	}

	private static bool IsHtml(HttpResponseMessage response) =>
		response.Content?.Headers.ContentType?.MediaType?.Contains("html", StringComparison.OrdinalIgnoreCase) == true;

	/// <summary>Error text of Azure DevOps (message) or Jira (errorMessages / errors), truncated.</summary>
	internal static string? RemoteMessage(string body)
	{
		if (string.IsNullOrWhiteSpace(body))
			return null;
		try
		{
			using var doc = JsonDocument.Parse(body);
			var root = doc.RootElement;
			if (root.ValueKind != JsonValueKind.Object)
				return null;
			if (root.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String)
				return Truncate(m.GetString());
			var parts = new List<string>();
			if (root.TryGetProperty("errorMessages", out var em) && em.ValueKind == JsonValueKind.Array)
				parts.AddRange(em.EnumerateArray().Select(e => e.ToString()));
			if (root.TryGetProperty("errors", out var er) && er.ValueKind == JsonValueKind.Object)
				parts.AddRange(er.EnumerateObject().Select(p => $"{p.Name}: {p.Value}"));
			return parts.Count == 0 ? null : Truncate(string.Join(" ", parts));
		}
		catch (JsonException)
		{
			return null;
		}
	}

	private static string? Truncate(string? value) => value is { Length: > 500 } ? value[..500] : value;

	// JSON helpers (tolerant: missing or null properties are null).

	protected static JsonElement? Prop(JsonElement element, string name) =>
		element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null ? value : null;

	protected static string? Str(JsonElement element, string name)
	{
		if (Prop(element, name) is not { } v)
			return null;
		return v.ValueKind == JsonValueKind.String ? v.GetString() : v.ToString();
	}

	protected static decimal? Dec(JsonElement element, string name)
	{
		if (Prop(element, name) is not { } v)
			return null;
		if (v.ValueKind == JsonValueKind.Number)
			return v.GetDecimal();
		return v.ValueKind == JsonValueKind.String && decimal.TryParse(v.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var d) ? d : null;
	}

	/// <summary>Parses ISO dates, also Jira's offset without colon (2026-12-01T10:15:30.000-0300).</summary>
	internal static DateTimeOffset? ParseInstant(string? value)
	{
		if (string.IsNullOrWhiteSpace(value))
			return null;
		var text = value.Trim();
		if (text.Length > 5 && (text[^5] == '+' || text[^5] == '-') && char.IsDigit(text[^4]) && text[^3] != ':')
			text = text[..^2] + ":" + text[^2..];
		return DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var result)
			? result
			: null;
	}

	/// <summary>Calendar day of a sprint boundary as the board wrote it (keeps the board's offset).</summary>
	internal static DateOnly? ParseDay(string? value)
	{
		if (string.IsNullOrWhiteSpace(value))
			return null;
		var text = value.Trim();
		if (text.Length >= 10 && DateOnly.TryParseExact(text[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
			return day;
		return ParseInstant(text) is { } instant ? DateOnly.FromDateTime(instant.UtcDateTime) : null;
	}

	protected static decimal RoundHours(decimal hours) => Math.Round(hours, 2, MidpointRounding.AwayFromZero);
}
