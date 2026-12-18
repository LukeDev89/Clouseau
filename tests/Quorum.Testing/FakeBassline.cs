using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Bassline.AspNetCore.Devices;
using Bassline.AuthSDK.Licensing;
using Bassline.OfflineLicense;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Quorum.Testing;

/// <summary>State of the server license that the fake Bassline answers in login and refresh.</summary>
public enum LicenseScenario
{
	Valid,
	Expired,
	/// <summary>Suspended for an unpaid invoice (Bassline does not accept another activation until it is lifted).</summary>
	Suspended,
	/// <summary>Deactivated (revoked) by Bassline.</summary>
	Revoked,
}

/// <summary>
/// Test Bassline server (Kestrel, dynamic port) with the contract of the real one (<c>LicenseValidatorController</c>) for what Quorum.Api uses as a
/// delegated server through the SDK: activation, login, refresh, app key and the license hub. Like the real one, it issues a <c>.lic</c> signed with
/// its own RSA key, demands the proof of possession of the <c>.lic</c> (HMAC of <c>licenseId|machineId|timestamp|nonce</c>) and signs the login lease
/// with a test issuer (<see cref="TestIssuerKey"/>, trusted only by the test host through <c>DevelopmentIssuerKeys</c>, which the SDK honours only in a
/// Debug build outside Production). The texts of the rejections are the real ones, so the SDK classifies them as in production. The seats of the
/// browsers live here (<see cref="Seats"/>, PROTOCOL §26.8). Quorum.Api never talks to the real Bassline in the tests.
/// </summary>
public sealed class FakeBassline : IAsyncDisposable
{
	public const string AppId = "Quorum-v1.0";
	public const string ValidKey = "QUORM-E2E00-VALID-00001";
	public const string LicenseId = "QRM-E2E-0001";
	public const string PlanCode = "quorum-pro";
	public const string TestIssuerKeyId = "quorum-tests-issuer";

	// Texts of the real Bassline (LicenseValidatorController).
	public const string ExpiredLoginMessage = "License has expired";
	public const string RevokedLoginMessage = "License has been deactivated";
	public const string SuspendedLoginMessage = "License access suspended due to unpaid invoice. Pay the pending period to restore access.";
	public const string InvalidKeyMessage = "Invalid activation key or license expired";
	public const string InvalidSignatureMessage = "Invalid signature";

	/// <summary>Test issuer of the login leases (PROTOCOL §24).</summary>
	public static OfflineLicenseSigner TestIssuer { get; } = new(RSA.Create(3072), TestIssuerKeyId);

	/// <summary>Public key of the test issuer (added to the SDK of the test API only).</summary>
	public static OfflineTrustedKey TestIssuerKey { get; } = TestIssuer.ExportTrustedKey();

	private static readonly Lock SignLock = new();

	private readonly WebApplication _app;
	private readonly ConcurrentDictionary<string, byte> _usedNonces = new();
	private readonly ConcurrentDictionary<string, string> _refreshTokens = new();
	private readonly Lock _licenseLock = new();
	private RSA _licenseKey = RSA.Create(2048);
	private string _currentLicenseFile = string.Empty;

	private FakeBassline(WebApplication app, int port)
	{
		_app = app;
		BaseUrl = new Uri($"http://127.0.0.1:{port}/");
		LicenseExpirationUtc = DateTime.UtcNow.AddYears(1);
		Seats.MaxUsers = () => MaxSeats;
		RenewLicense();
	}

	public Uri BaseUrl { get; }

	/// <summary>State applied to the next login, refresh and activation.</summary>
	public LicenseScenario Scenario { get; set; } = LicenseScenario.Valid;

	public ConcurrentQueue<string> Requests { get; } = new();

	/// <summary>No network: every request answers 503 (it is still recorded in <see cref="Requests"/>).</summary>
	public bool Unavailable { get; set; }

	/// <summary>Messages to support received in <c>POST api/feedback/app</c> (license session and app signature of the server).</summary>
	public ConcurrentQueue<JsonNode> Feedback { get; } = new();

	public int CountRequests(string path) => Requests.Count(r => r.EndsWith(" " + path, StringComparison.Ordinal));

	/// <summary>Seats of the license (browsers). The real Quorum plan has more; the tests do not need them.</summary>
	public int MaxSeats { get; set; } = 10;

	/// <summary>Machines with a seat of the server license itself (the API).</summary>
	public ConcurrentDictionary<string, DateTime> Machines { get; } = new();

	/// <summary>Seats of the browsers (PROTOCOL §26.8), with the exact rules of Bassline.</summary>
	public InMemoryDelegatedSeatAuthority Seats { get; } = new();

	public DateTime LicenseExpirationUtc { get; set; }

	public string CurrentLicenseFile
	{
		get
		{
			lock (_licenseLock)
				return _currentLicenseFile;
		}
	}

	public IHubContext<FakeLicenseHub> Hub => _app.Services.GetRequiredService<IHubContext<FakeLicenseHub>>();

	public static async Task<FakeBassline> StartAsync()
	{
		var port = FreePort.Next();
		var builder = WebApplication.CreateSlimBuilder();
		builder.WebHost.UseKestrel(o => o.ListenLocalhost(port));
		builder.Logging.ClearProviders();
		builder.Services.AddSignalR();
		var app = builder.Build();
		var fake = new FakeBassline(app, port);
		fake.Map(app);
		await app.StartAsync();
		return fake;
	}

	/// <summary>Renewal in the real server: the <c>.lic</c> is signed again with another key (the old file no longer proves possession).</summary>
	public void RenewLicense(DateTime? newExpirationUtc = null)
	{
		lock (_licenseLock)
		{
			if (newExpirationUtc is { } expiration)
				LicenseExpirationUtc = expiration;
			_licenseKey.Dispose();
			_licenseKey = RSA.Create(2048);
			_currentLicenseFile = SignFile(_licenseKey, PrimaryData(LicenseExpirationUtc, MaxSeats), BaseUrl);
		}
	}

	private void Map(WebApplication app)
	{
		app.Use(async (ctx, next) =>
		{
			Requests.Enqueue($"{ctx.Request.Method} {ctx.Request.Path}");
			if (Unavailable)
			{
				ctx.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
				return;
			}
			await next();
		});

		app.MapPost("/api/license-validator/activate", async Task<IResult> (HttpContext ctx) =>
		{
			var body = await JsonNode.ParseAsync(ctx.Request.Body);
			return Activation(Normalize(body?["activationKey"]?.GetValue<string>() ?? ""), body?["machineId"]?.GetValue<string>() ?? "");
		});
		app.MapPost("/api/license-validator/login", async Task<IResult> (HttpContext ctx) => Login(await JsonNode.ParseAsync(ctx.Request.Body)));
		app.MapPost("/api/license-validator/refresh", async Task<IResult> (HttpContext ctx) => Refresh(await JsonNode.ParseAsync(ctx.Request.Body)));
		app.MapPost("/api/license-validator/app-key", async Task<IResult> (HttpContext ctx) =>
		{
			var body = await JsonNode.ParseAsync(ctx.Request.Body);
			if (CheckProof(body, out _) is not null)
				return Results.Json(new { success = false, error = "Invalid license proof" }, statusCode: 401);
			MarkNonceUsed(body);
			return Results.Json(new { success = true, appSignatureAppId = AppId, appSignatureKey = AppSignatureKey });
		});
		// Support message of a licensed app (FeedbackController of the real Bassline): license JWT and app signature required.
		app.MapPost("/api/feedback/app", async Task<IResult> (HttpContext ctx) =>
		{
			var authorization = ctx.Request.Headers.Authorization.ToString();
			if (!authorization.StartsWith("Bearer ", StringComparison.Ordinal) || authorization.Length <= "Bearer ".Length)
				return Results.Json(new { success = false, error = "Missing license identity." }, statusCode: 401);
			if (ctx.Request.Headers["X-App-Id"].ToString() != AppId || string.IsNullOrEmpty(ctx.Request.Headers["X-App-Signature"].ToString()))
				return Results.Json(new { success = false, error = "Invalid application signature." }, statusCode: 403);
			var body = await JsonNode.ParseAsync(ctx.Request.Body) ?? new JsonObject();
			Feedback.Enqueue(body);
			return Results.Json(new { success = true, id = Guid.NewGuid() });
		});
		app.MapHub<FakeLicenseHub>("/hubs/license");
		app.MapFallback(() => Results.NotFound());
	}

	private const string AppSignatureKey = "quorum-e2e-app-signature-key";

	private static string Normalize(string key) => key.Replace("-", "", StringComparison.Ordinal).ToUpperInvariant();

	private IResult Activation(string key, string machineId)
	{
		if (key != Normalize(ValidKey))
			return Results.Json(new { success = false, error = InvalidKeyMessage }, statusCode: 404);
		// A suspended license is not activated again until Bassline lifts the suspension.
		if (Scenario == LicenseScenario.Suspended)
			return Results.Json(new { success = false, error = SuspendedLoginMessage }, statusCode: 400);
		if (TryTakeSeat(machineId) is { } seatError)
			return Results.Json(new { success = false, error = seatError }, statusCode: 400);

		// The key of an expired or deactivated license that was renewed or reactivated in Bassline activates again.
		Scenario = LicenseScenario.Valid;
		return Results.Json(new
		{
			success = true,
			licenseFileContent = CurrentLicenseFile,
			appSignatureAppId = AppId,
			appSignatureKey = AppSignatureKey,
			clientDeployment = (object?)null,
			liberationFileContent = (string?)null,
			offlineAfterActivation = false,
		});
	}

	private IResult? ScenarioRejection() => Scenario switch
	{
		LicenseScenario.Expired => Results.Json(new { success = false, errorMessage = ExpiredLoginMessage }, statusCode: 400),
		LicenseScenario.Suspended => Results.Json(new { success = false, errorMessage = SuspendedLoginMessage }, statusCode: 400),
		LicenseScenario.Revoked => Results.Json(new { success = false, errorMessage = RevokedLoginMessage }, statusCode: 400),
		_ => null,
	};

	private IResult Login(JsonNode? body)
	{
		// Same order as the real server: license state, proof of possession and seat.
		if (ScenarioRejection() is { } rejected)
			return rejected;
		if (CheckProof(body, out var machineId) is { } rejection)
			return rejection;
		if (TryTakeSeat(machineId) is { } seatError)
			return Results.Json(new { success = false, errorMessage = seatError }, statusCode: 400);

		MarkNonceUsed(body);
		var refreshToken = "rt-" + Guid.NewGuid().ToString("N");
		_refreshTokens[machineId] = refreshToken;
		return LoginSuccess(refreshToken, machineId, body?["nonce"]?.GetValue<string>());
	}

	private IResult Refresh(JsonNode? body)
	{
		if (ScenarioRejection() is { } rejected)
			return rejected;
		var machineId = body?["machineId"]?.GetValue<string>() ?? "";
		var token = body?["refreshToken"]?.GetValue<string>() ?? "";
		if (body?["licenseId"]?.GetValue<string>() != LicenseId)
			return Results.Json(new { success = false, errorMessage = "License not found" }, statusCode: 404);
		if (!Machines.ContainsKey(machineId))
			return Results.Json(new { success = false, errorMessage = "Machine ID mismatch" }, statusCode: 400);
		if (!_refreshTokens.TryGetValue(machineId, out var expected) || expected != token)
			return Results.Json(new { success = false, errorMessage = "Invalid refresh token. Sign in again." }, statusCode: 401);

		var next = "rt-" + Guid.NewGuid().ToString("N");
		_refreshTokens[machineId] = next;
		return LoginSuccess(next, machineId, body?["nonce"]?.GetValue<string>());
	}

	private IResult LoginSuccess(string refreshToken, string machineId, string? nonce) => Results.Json(new
	{
		success = true,
		accessToken = UnsignedJwt(DateTimeOffset.UtcNow.AddHours(8)),
		refreshToken,
		expiresAt = DateTime.UtcNow.AddHours(8),
		licenseId = LicenseId,
		licenseExpirationDate = LicenseExpirationUtc,
		maxUsers = MaxSeats,
		liberationFileContent = (string?)null,
		offlineAfterActivation = false,
		maxOfflineDays = 30,
		lease = Lease(machineId, nonce),
	});

	/// <summary>Login lease like <c>IssuerCountersigner.SignLoginLease</c> of the real server (PROTOCOL §24).</summary>
	private object Lease(string machineId, string? nonce)
	{
		var data = new JsonObject
		{
			["v"] = 1,
			["type"] = "bassline.login-lease",
			["licenseId"] = LicenseId,
			["machineId"] = machineId,
			["nonce"] = nonce ?? string.Empty,
			["issuedAt"] = OfflineLicenseFormat.FormatUtc(DateTime.UtcNow),
			["licenseExpiresAt"] = OfflineLicenseFormat.FormatUtc(LicenseExpirationUtc.ToUniversalTime()),
		}.ToJsonString();
		string signature;
		lock (SignLock)
			signature = TestIssuer.SignDetached(IssuerCountersignature.LoginLeaseDomain, data);
		return new { data, issuerKeyId = TestIssuer.KeyId, signature };
	}

	/// <summary>Proof of possession of the <c>.lic</c> like <c>RequestSignatureValidator</c> of the real server. Null if valid.</summary>
	private IResult? CheckProof(JsonNode? body, out string machineId)
	{
		machineId = body?["machineId"]?.GetValue<string>() ?? "";
		var licenseId = body?["licenseId"]?.GetValue<string>() ?? "";
		var timestamp = body?["timestamp"]?.GetValue<string>() ?? "";
		var nonce = body?["nonce"]?.GetValue<string>() ?? "";
		var signature = body?["signature"]?.GetValue<string>() ?? "";

		if (!long.TryParse(timestamp, NumberStyles.None, CultureInfo.InvariantCulture, out var unix)
			|| Math.Abs(DateTimeOffset.UtcNow.ToUnixTimeSeconds() - unix) > 300)
			return Results.Json(new { success = false, errorMessage = "Request timestamp is invalid or expired" }, statusCode: 400);
		if (string.IsNullOrEmpty(nonce) || _usedNonces.ContainsKey(nonce))
			return Results.Json(new { success = false, errorMessage = "Request has already been processed" }, statusCode: 400);
		if (licenseId != LicenseId)
			return Results.Json(new { success = false, errorMessage = "License not found" }, statusCode: 404);
		if (string.IsNullOrEmpty(machineId))
			return Results.Json(new { success = false, errorMessage = InvalidSignatureMessage }, statusCode: 401);

		string fileSignature;
		lock (_licenseLock)
			fileSignature = JsonNode.Parse(_currentLicenseFile)!["Signature"]!.GetValue<string>();
		using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(fileSignature));
		var expected = Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes($"{licenseId}|{machineId}|{timestamp}|{nonce}")));
		return CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expected), Encoding.ASCII.GetBytes(signature))
			? null
			: Results.Json(new { success = false, errorMessage = InvalidSignatureMessage }, statusCode: 401);
	}

	private void MarkNonceUsed(JsonNode? body) => _usedNonces.TryAdd(body?["nonce"]?.GetValue<string>() ?? "", 0);

	private string? TryTakeSeat(string machineId)
	{
		if (string.IsNullOrEmpty(machineId))
			return "Machine ID is required";
		lock (Machines)
		{
			if (!Machines.ContainsKey(machineId) && Machines.Count >= MaxSeats)
				return "Maximum license activations reached";
			Machines[machineId] = DateTime.UtcNow;
			return null;
		}
	}

	private static string PrimaryData(DateTime expirationUtc, int maxUsers) => JsonSerializer.Serialize(new Dictionary<string, object>
	{
		["CompanyName"] = "Consultora de Pruebas SA",
		["ExpirationDate"] = expirationUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
		["IssuedDate"] = DateTime.UtcNow.AddDays(-1).ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
		["MaxUsers"] = maxUsers,
		["LicenseId"] = LicenseId,
		["TopologyType"] = "DelegatedServer",
		["LicenseKind"] = "Primary",
		["PlanCode"] = PlanCode,
	});

	private static string SignFile(RSA key, string data, Uri apiUrl)
	{
		var signature = Convert.ToBase64String(key.SignData(Encoding.UTF8.GetBytes(data), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
		return JsonSerializer.Serialize(new Dictionary<string, string>
		{
			["Data"] = data,
			["Signature"] = signature,
			["PublicKey"] = key.ExportRSAPublicKeyPem(),
			["Version"] = "1.0",
			["ApiUrl"] = apiUrl.ToString().TrimEnd('/'),
		});
	}

	private static string UnsignedJwt(DateTimeOffset expires)
	{
		static string B64(string json) => Convert.ToBase64String(Encoding.UTF8.GetBytes(json)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
		return $"{B64("{\"alg\":\"none\",\"typ\":\"JWT\"}")}.{B64($"{{\"sub\":\"{LicenseId}\",\"exp\":{expires.ToUnixTimeSeconds()}}}")}.";
	}

	public async ValueTask DisposeAsync()
	{
		await _app.StopAsync();
		await _app.DisposeAsync();
		_licenseKey.Dispose();
	}
}

/// <summary>License hub of the fake Bassline: accepts the registration and the heartbeat of the server.</summary>
public sealed class FakeLicenseHub : Hub
{
	public Task RegisterClient(string licenseId, string machineId, string appName, string appVersion) => Task.CompletedTask;

	public Task Heartbeat() => Task.CompletedTask;
}

/// <summary>Free TCP ports for the test hosts.</summary>
public static class FreePort
{
	public static int Next()
	{
		using var listener = new TcpListener(IPAddress.Loopback, 0);
		listener.Start();
		var port = ((IPEndPoint)listener.LocalEndpoint).Port;
		listener.Stop();
		return port;
	}
}
