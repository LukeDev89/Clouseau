using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Bassline.AuthSDK.Security;
using Bassline.OfflineLicense;

namespace Quorum.Testing;

/// <summary>
/// Real server license for a test Quorum.Api (without the development bypass): fake Bassline (never the real one), its own folder for the
/// <c>.lic</c> and the installer folder (PROTOCOL §25), and its own secure storage (%LocalAppData%\&lt;StorageKey&gt;). Everything is deleted at the end.
/// </summary>
public sealed class ServerLicenseEnvironment : IAsyncDisposable
{
	private ServerLicenseEnvironment(FakeBassline bassline)
	{
		Bassline = bassline;
		var id = Guid.NewGuid().ToString("N")[..10];
		DataDirectory = Path.Combine(Path.GetTempPath(), "quorum-license-tests", id);
		StorageKey = "QuorumApiTest_" + id;
		Directory.CreateDirectory(DataDirectory);
	}

	public FakeBassline Bassline { get; }
	public string DataDirectory { get; }
	public string StorageKey { get; }
	public string LicenseFile => Path.Combine(DataDirectory, "server.lic");
	public string ProvisioningFolder => Path.Combine(DataDirectory, "provisioning");

	public string ServerOfflineFile => Path.Combine(ProvisioningFolder, ServerLicenseProvisioning.OfflineFileName);

	public static async Task<ServerLicenseEnvironment> CreateAsync() => new(await FakeBassline.StartAsync());

	/// <summary>What the Bassline installer does with <c>--license-key</c>: it leaves the key protected with machine DPAPI (Windows only).</summary>
	public void ProvisionKey(string key = FakeBassline.ValidKey) =>
		ServerLicenseProvisioning.WriteKeyFile(ProvisioningFolder, ServerLicenseProvisioning.CreateRecord(FakeBassline.AppId, key, null, "tests"));

	/// <summary>
	/// Test issuer of <c>.blic</c> files. It only exists in the tests: the test host replaces the offline license service with one that also
	/// trusts this key (the API only knows the keys embedded in the SDK).
	/// </summary>
	public static OfflineLicenseSigner OfflineIssuer { get; } = new(RSA.Create(3072), "quorum-tests-offline");

	public static OfflineTrustedKey OfflineIssuerKey { get; } = OfflineIssuer.ExportTrustedKey();

	/// <summary>
	/// What the installer does with <c>--server-blic</c>: it leaves a signed <c>.blic</c> for THIS machine (fingerprint §18.2 with the AppId
	/// of the server). <paramref name="topology"/> = <c>Standalone</c> simulates a desktop file.
	/// </summary>
	public void WriteServerOfflineLicense(string topology = OfflineLicenseTopologies.DelegatedServer, int maxUsers = 3, DateTime? expiresUtc = null)
	{
		var machine = OfflineMachineFingerprint.Describe(FakeBassline.AppId);
		if (!machine.IsAvailable)
			throw new InvalidOperationException("This machine has no machine identifier (§18.2).");
		var now = DateTime.UtcNow;
		var payload = new OfflineLicensePayload
		{
			Serial = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant(),
			AppId = FakeBassline.AppId,
			LicenseId = FakeBassline.LicenseId,
			Buyer = "Exempt test client",
			MachineHash = machine.MachineHash!,
			IssuedAt = now.AddMinutes(-5),
			NotBefore = now.AddMinutes(-5),
			ExpiresAt = expiresUtc ?? now.AddYears(1),
			MaxUsers = maxUsers,
			Topology = topology,
			RequestNonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant(),
		};
		Directory.CreateDirectory(ProvisioningFolder);
		File.WriteAllText(ServerOfflineFile, OfflineIssuer.Sign(payload));
	}

	/// <summary>
	/// Configuration of the API for this license (environment variables read when the host is built). The URL of Bassline goes by configuration
	/// and not by BASSLINE_API_BASE_URL (process-wide): the API of other test collections running at the same time never sees it.
	/// </summary>
	public IReadOnlyDictionary<string, string?> Settings => new Dictionary<string, string?>
	{
		["BasslineServerLicense__AllowDevelopmentBypass"] = "false",
		["BasslineServerLicense__BasslineApiBaseUrl"] = Bassline.BaseUrl.ToString().TrimEnd('/'),
		["BasslineServerLicense__LicenseFilePath"] = LicenseFile,
		["BasslineServerLicense__StorageKey"] = StorageKey,
		["BasslineServerLicense__ProvisioningFolder"] = ProvisioningFolder,
		["BasslineServerLicense__LicenseKey"] = "",
		["BasslineServerLicense__BackgroundRefresh"] = "false",
		["BasslineAuth__DevBypassLicense"] = "false",
		// The fake Bassline cannot countersign the .lic with the real issuer key (the login lease is verified with the test issuer).
		["BasslineAuth__LicenseVerification"] = "Compatible",
		["BasslineAuth__MaxRetryAttempts"] = "0",
		["BasslineAuth__RequestTimeoutSeconds"] = "5",
		// Every test browser signs from the same address (loopback): the limit of 30 device challenges per minute and IP is for real networks.
		["BasslineDeviceProof__ChallengesPerMinutePerIp"] = "100000",
	};

	public async ValueTask DisposeAsync()
	{
		await Bassline.DisposeAsync();
		DeleteDirectory(DataDirectory);
		DeleteDirectory(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), StorageKey));
	}

	private static void DeleteDirectory(string dir)
	{
		try
		{
			if (Directory.Exists(dir))
				Directory.Delete(dir, recursive: true);
		}
		catch (IOException)
		{
		}
		catch (UnauthorizedAccessException)
		{
		}
	}
}

/// <summary>
/// A test browser with its own installation key (PROTOCOL §26): signs the requests that take or use a seat like the SDK of the web does
/// (challenge of the API, canonical text, ECDSA P-256).
/// </summary>
public sealed class TestDevice(string machineId) : IDisposable
{
	public string MachineId { get; } = machineId;

	public ECDsa Key { get; } = BasslineDeviceProof.CreateKey();

	/// <summary>Answer of the last challenge that failed (the request then went unsigned, as the SDK of the web does).</summary>
	public string? LastChallengeFailure { get; private set; }

	/// <summary>Sends <paramref name="method"/> <paramref name="path"/> signed with a fresh challenge (unsigned if the API gives no challenge).</summary>
	public async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string path, object? body = null, string? username = null)
	{
		DeviceProofHeaders? headers = null;
		var challenge = await client.PostAsJsonAsync(BasslineDeviceIdentity.DelegatedChallengePath, new { });
		if (challenge.IsSuccessStatusCode)
		{
			var nonce = JsonNode.Parse(await challenge.Content.ReadAsStringAsync())?["nonce"]?.GetValue<string>()
				?? throw new InvalidOperationException("The challenge has no nonce.");
			headers = DeviceProofHeaders.Create(Key, method.Method, path, MachineId, nonce, DateTimeOffset.UtcNow, username);
		}
		else
			LastChallengeFailure = $"{(int)challenge.StatusCode} {await challenge.Content.ReadAsStringAsync()}";
		var request = new HttpRequestMessage(method, path);
		if (body is not null)
			request.Content = JsonContent.Create(body, body.GetType());
		if (headers is not null)
			BasslineDeviceIdentity.ApplyTo(request, headers);
		return await client.SendAsync(request);
	}

	public void Dispose() => Key.Dispose();
}

/// <summary>The four states in which the server license is not valid.</summary>
public enum ServerLicenseCase
{
	/// <summary>The server has no license (new installation or the <c>.lic</c> was deleted).</summary>
	NotActivated,
	Expired,
	/// <summary>Suspended by Bassline for an unpaid invoice.</summary>
	Suspended,
	/// <summary>Deactivated (revoked) by Bassline.</summary>
	Revoked,
}

/// <summary>Drives the server license of a test API with a real license (<see cref="QuorumApiFactory.License"/>).</summary>
public static class ServerLicenseControl
{
	/// <summary>Code of the standard status (<c>GET /api/bassline/license/status</c>) for each case.</summary>
	public static string StatusCode(ServerLicenseCase state) => state switch
	{
		ServerLicenseCase.NotActivated => "not_activated",
		ServerLicenseCase.Expired => "expired",
		ServerLicenseCase.Suspended => "suspended_unpaid",
		_ => "revoked",
	};

	/// <summary>Activates (or renews) the server license from the server itself (loopback), as the installation does.</summary>
	public static async Task ActivateServerAsync(this QuorumApiFactory api, string key = FakeBassline.ValidKey)
	{
		using var client = api.CreateClient();
		var response = await client.PostAsJsonAsync("/api/License/server/activate", new { activationKey = key });
		if (!response.IsSuccessStatusCode)
			throw new InvalidOperationException($"The server license could not be activated: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
	}

	/// <summary>Leaves the server license in <paramref name="state"/> (as Bassline or the installation would) and checks that the SDK sees it.</summary>
	public static async Task BreakServerLicenseAsync(this QuorumApiFactory api, ServerLicenseCase state)
	{
		var license = api.License ?? throw new InvalidOperationException("The API runs with the development bypass, not with a real license.");
		switch (state)
		{
			case ServerLicenseCase.NotActivated:
				File.Delete(license.LicenseFile);
				break;
			case ServerLicenseCase.Expired:
				license.Bassline.Scenario = LicenseScenario.Expired;
				break;
			case ServerLicenseCase.Suspended:
				license.Bassline.Scenario = LicenseScenario.Suspended;
				break;
			case ServerLicenseCase.Revoked:
				license.Bassline.Scenario = LicenseScenario.Revoked;
				break;
		}
		await api.RunLicenseCycleAsync(full: true);
		if (api.LicenseState.IsValid)
			throw new InvalidOperationException($"The server license is still valid after {state}.");
	}

	/// <summary>Bassline renews or reactivates the license (or the key is entered again): the server license is valid again.</summary>
	public static async Task RestoreServerLicenseAsync(this QuorumApiFactory api)
	{
		var license = api.License ?? throw new InvalidOperationException("The API runs with the development bypass, not with a real license.");
		license.Bassline.Scenario = LicenseScenario.Valid;
		if (File.Exists(license.LicenseFile))
			await api.RunLicenseCycleAsync(full: true);
		if (!api.LicenseState.IsValid)
			await api.ActivateServerAsync();
		if (!api.LicenseState.IsValid)
			throw new InvalidOperationException($"The server license did not come back: {api.LicenseState.Failure} {api.LicenseState.Detail}");
	}
}
