using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Bassline.AspNetCore.Licensing;
using Bassline.AuthSDK.Licensing;
using Bassline.OfflineLicense;
using Quorum.Contracts.Security;
using Quorum.Contracts.Settings;
using Quorum.Testing;

namespace Quorum.IntegrationTests.Security;

/// <summary>
/// Server license provisioned by the Bassline installer (PROTOCOL §25 and §18.7), as in Tecton: the real Quorum.Api takes the key the installer
/// left (license-key.json with machine DPAPI, in a temporary folder through <c>BasslineServerLicense:ProvisioningFolder</c>) and activates itself;
/// a server <c>.blic</c> licenses it without network; a desktop one does not; and with a provisioned key activating from the network is only for
/// administrators. Everything is the Bassline SDK: Quorum has no provisioning code of its own.
/// </summary>
public sealed class ServerLicenseProvisioningTests
{
	private const string Activations = "/api/license-validator/activate";
	private const string Logins = "/api/license-validator/login";
	private const string StatusPath = "/api/bassline/license/status";
	private const string BrowserId = "it-provisioning-browser-01";

	[Fact]
	public async Task With_the_installer_key_the_server_activates_itself_and_does_not_activate_again_on_restart()
	{
		if (!OperatingSystem.IsWindows())
			return; // Machine DPAPI: the license-key.json of the installer only exists on Windows.
		await using var license = await ServerLicenseEnvironment.CreateAsync();
		license.ProvisionKey();
		await using var host = await LicensedHost.StartAsync("quorum_prov_key", license);

		// Nobody activated anything: the startup used the provisioned key against Bassline with the machine of the server.
		Assert.True(host.Api.LicenseState.IsValid, $"{host.Api.LicenseState.Failure} {host.Api.LicenseState.Detail}");
		Assert.Equal(FakeBassline.LicenseId, host.Api.LicenseState.LicenseId);
		Assert.Equal(1, license.Bassline.CountRequests(Activations));
		Assert.Equal(ServerLicenseProvisioning.Fingerprint(FakeBassline.ValidKey), File.ReadAllText(license.LicenseFile + ".source").Trim());

		// Standard status of the SDK (PROTOCOL §5.13.1): installer key, without .blic and without revealing the key.
		var status = await GetJsonAsync(host.Api, StatusPath);
		Assert.True(status!["valid"]!.GetValue<bool>());
		Assert.True(status["provisioned"]!.GetValue<bool>());
		Assert.Equal("installer", status["provisioningSource"]!.GetValue<string>());
		Assert.False(status["serverOfflineFile"]!.GetValue<bool>());
		Assert.DoesNotContain(FakeBassline.ValidKey, status.ToJsonString());

		// The browsers link themselves with the same key, recognized by the SDK without activating it again in Bassline.
		using var browser = new TestDevice(BrowserId);
		var paired = await browser.SendAsync(host.Api.CreateClient(), HttpMethod.Post, "/api/License/activate",
			new { activationKey = FakeBassline.ValidKey, machineId = BrowserId });
		Assert.True(paired.IsSuccessStatusCode, await paired.Content.ReadAsStringAsync());
		Assert.Equal(1, license.Bassline.CountRequests(Activations));

		// Second startup: the .lic already belongs to that key, so it only validates.
		var logins = license.Bassline.CountRequests(Logins);
		await host.RestartAsync();
		Assert.True(host.Api.LicenseState.IsValid, $"{host.Api.LicenseState.Failure} {host.Api.LicenseState.Detail}");
		Assert.Equal(1, license.Bassline.CountRequests(Activations));
		Assert.True(license.Bassline.CountRequests(Logins) > logins);
		await TestData.EnsureAdminPasswordChangedAsync(host.Api);
		var login = await browser.SendAsync(host.Api.CreateClient(), HttpMethod.Post, "/api/auth/login",
			new LoginRequest { UserName = TestSettings.AdminUserName, Password = TestSettings.AdminPasswordChanged, MachineId = BrowserId }, TestSettings.AdminUserName);
		Assert.True(login.IsSuccessStatusCode, await login.Content.ReadAsStringAsync());
	}

	[Fact]
	public async Task A_provisioned_key_that_Bassline_rejects_leaves_the_server_without_license_and_says_so()
	{
		if (!OperatingSystem.IsWindows())
			return;
		await using var license = await ServerLicenseEnvironment.CreateAsync();
		license.ProvisionKey("QUORM-WRONG-KEY00-00001");
		await using var host = await LicensedHost.StartAsync("quorum_prov_rejected", license);

		Assert.False(host.Api.LicenseState.IsValid);
		Assert.Equal(ServerLicenseFailure.NotActivated, host.Api.LicenseState.Failure);
		Assert.False(File.Exists(license.LicenseFile));
		var status = await GetJsonAsync(host.Api, StatusPath);
		Assert.False(status!["valid"]!.GetValue<bool>());
		Assert.Equal("not_activated", status["status"]!.GetValue<string>());
		Assert.True(status["provisioned"]!.GetValue<bool>());
		Assert.DoesNotContain("QUORM-WRONG", status.ToJsonString());

		// From a browser of the network (without a session) the server cannot be activated with another key. From the server itself it can
		// (SDK 1.24.3: with the license invalid nobody can sign in, so loopback is enough even with a provisioned key).
		using var browser = new TestDevice(BrowserId);
		var remote = await PostAsync(host.Api, "/api/License/server/activate", new { activationKey = FakeBassline.ValidKey }, remoteIp: "192.168.50.20");
		Assert.Equal(HttpStatusCode.Unauthorized, remote.Status);
		Assert.Equal(BasslineDelegatedCodes.ServerActivationRequiresAdmin, remote.Body?["code"]?.GetValue<string>());
		Assert.Equal(1, license.Bassline.CountRequests(Activations));
		Assert.Equal(HttpStatusCode.OK, (await PostAsync(host.Api, "/api/License/server/activate", new { activationKey = FakeBassline.ValidKey })).Status);
		Assert.True(host.Api.LicenseState.IsValid, $"{host.Api.LicenseState.Failure} {host.Api.LicenseState.Detail}");
	}

	[Fact]
	public async Task Without_network_a_valid_server_blic_licenses_the_server()
	{
		await using var license = await ServerLicenseEnvironment.CreateAsync();
		license.WriteServerOfflineLicense(maxUsers: 3);
		// Without network: Bassline answers nothing (no activation, no login, no revocation query of the file).
		license.Bassline.Unavailable = true;
		await using var host = await LicensedHost.StartAsync("quorum_prov_blic", license);

		Assert.True(host.Api.LicenseState.IsValid, $"{host.Api.LicenseState.Failure} {host.Api.LicenseState.Detail}");
		Assert.Equal(FakeBassline.LicenseId, host.Api.LicenseState.LicenseId);
		Assert.Equal(3, host.Api.LicenseState.MaxUsers);
		Assert.False(File.Exists(license.LicenseFile));
		var status = await GetJsonAsync(host.Api, StatusPath);
		Assert.True(status!["serverOfflineFile"]!.GetValue<bool>());
		Assert.False(status["provisioned"]!.GetValue<bool>());
		Assert.Equal(3, status["maxUsers"]!.GetValue<int>());

		// Still valid after a restart, without network.
		await host.RestartAsync();
		Assert.True(host.Api.LicenseState.IsValid, $"{host.Api.LicenseState.Failure} {host.Api.LicenseState.Detail}");
		Assert.Equal(0, license.Bassline.CountRequests(Logins));
	}

	[Fact]
	public async Task A_desktop_blic_does_not_license_the_server()
	{
		await using var license = await ServerLicenseEnvironment.CreateAsync();
		license.WriteServerOfflineLicense(topology: OfflineLicenseTopologies.Standalone);
		await using var host = await LicensedHost.StartAsync("quorum_prov_blic_desktop", license);

		Assert.False(host.Api.LicenseState.IsValid);
		Assert.Equal(ServerLicenseFailure.NotActivated, host.Api.LicenseState.Failure);
		var status = await GetJsonAsync(host.Api, StatusPath);
		Assert.False(status!["valid"]!.GetValue<bool>());
		Assert.Equal("wrong_topology", status["status"]!.GetValue<string>());
		Assert.True(status["serverOfflineFile"]!.GetValue<bool>());

		// Nobody signs in.
		var login = await PostAsync(host.Api, "/api/auth/login",
			new LoginRequest { UserName = TestSettings.AdminUserName, Password = TestSettings.AdminPassword, MachineId = BrowserId });
		Assert.Equal(HttpStatusCode.ServiceUnavailable, login.Status);
		Assert.False(string.IsNullOrWhiteSpace(login.Body?["reason"]?.GetValue<string>()));
		Assert.Equal(0, license.Bassline.CountRequests(Logins));
	}

	[Fact]
	public async Task With_a_provisioned_key_activating_from_the_network_is_only_for_administrators()
	{
		if (!OperatingSystem.IsWindows())
			return;
		await using var license = await ServerLicenseEnvironment.CreateAsync();
		license.ProvisionKey();
		await using var host = await LicensedHost.StartAsync("quorum_prov_admin", license);
		Assert.True(host.Api.LicenseState.IsValid, $"{host.Api.LicenseState.Failure} {host.Api.LicenseState.Detail}");
		var activations = license.Bassline.CountRequests(Activations);
		var request = new { activationKey = FakeBassline.ValidKey };

		// Anonymous, even from the server itself (loopback): 401.
		var anonymous = await PostAsync(host.Api, "/api/License/server/activate", request);
		Assert.Equal(HttpStatusCode.Unauthorized, anonymous.Status);
		Assert.Equal(BasslineDelegatedCodes.ServerActivationRequiresAdmin, anonymous.Body?["code"]?.GetValue<string>());

		// With a session but without the settings permission: 403.
		var collaborator = await host.SessionAsync(TestData.Unique("colab"), "Collaborator");
		var notAdmin = await PostAsync(host.Api, "/api/License/server/activate", request, token: collaborator);
		Assert.Equal(HttpStatusCode.Forbidden, notAdmin.Status);
		Assert.Equal(BasslineDelegatedCodes.ServerActivationRequiresAdmin, notAdmin.Body?["code"]?.GetValue<string>());
		Assert.Equal(activations, license.Bassline.CountRequests(Activations));

		// Administrator (Settings.Settings): can replace the license, also from another computer.
		var admin = await host.AdminSessionAsync();
		var allowed = await PostAsync(host.Api, "/api/License/server/activate", request, token: admin, remoteIp: "192.168.50.20");
		Assert.Equal(HttpStatusCode.OK, allowed.Status);
		Assert.Equal(activations + 1, license.Bassline.CountRequests(Activations));
		Assert.True(host.Api.LicenseState.IsValid);
	}

	[Fact]
	public async Task The_contact_with_Bassline_goes_through_the_server_license_and_only_for_administrators()
	{
		await using var license = await ServerLicenseEnvironment.CreateAsync();
		await using var host = await LicensedHost.StartAsync("quorum_bassline_contact", license);
		await host.Api.ActivateServerAsync();
		var admin = await host.AdminSessionAsync();
		var message = new { type = 3, name = "Ana Admin", email = "ana@quorum.test", subject = "Consulta de prueba", body = "¿Cómo agrego puestos?" };

		// The browser never talks to Bassline: the relay of the SDK (MapBasslineDelegatedLicenseEndpoints) sends it with the server license. The
		// administrator is the one declared in code (QuorumBassline: permission System.Settings).
		var sent = await PostAsync(host.Api, "/api/License/support/contact", message, token: admin);
		Assert.Equal(HttpStatusCode.NoContent, sent.Status);
		var received = Assert.Single(license.Bassline.Feedback);
		Assert.Equal("Consulta de prueba", received["subject"]!.GetValue<string>());
		Assert.Equal("ana@quorum.test", received["email"]!.GetValue<string>());
		Assert.Equal(3, received["type"]!.GetValue<int>());

		// Invalid message: rejected by the SDK before going to Bassline.
		var invalid = await PostAsync(host.Api, "/api/License/support/contact", new { type = 3, name = "Ana", email = "no-es-correo", subject = "x", body = "y" }, token: admin);
		Assert.Equal(HttpStatusCode.BadRequest, invalid.Status);

		// Only administrators.
		var collaborator = await host.SessionAsync(TestData.Unique("colab"), "Collaborator");
		Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(host.Api, "/api/License/support/contact", message, token: collaborator)).Status);
		Assert.Single(license.Bassline.Feedback);
	}

	private static async Task<JsonNode?> GetJsonAsync(QuorumApiFactory api, string path)
	{
		using var client = api.CreateClient();
		var response = await client.GetAsync(path);
		Assert.Equal(HttpStatusCode.OK, response.StatusCode);
		return JsonNode.Parse(await response.Content.ReadAsStringAsync());
	}

	private static async Task<(HttpStatusCode Status, JsonNode? Body)> PostAsync(QuorumApiFactory api, string path, object body, string? remoteIp = null, string? token = null)
	{
		using var client = api.CreateClient();
		using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(body, body.GetType()) };
		if (remoteIp is not null)
			request.Headers.Add(QuorumApiFactory.RemoteIpHeader, remoteIp);
		if (token is not null)
			request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
		var response = await client.SendAsync(request);
		var text = await response.Content.ReadAsStringAsync();
		return (response.StatusCode, string.IsNullOrWhiteSpace(text) ? null : JsonNode.Parse(text));
	}

	/// <summary>A Quorum.Api with the real server license over its own database, which can be restarted over the same database and license.</summary>
	private sealed class LicensedHost : IAsyncDisposable
	{
		private readonly ServerLicenseEnvironment _license;
		private readonly TestDevice _browser = new(BrowserId + "-session");
		private bool _paired;

		private LicensedHost(string connection, ServerLicenseEnvironment license)
		{
			ConnectionString = connection;
			_license = license;
			Api = new QuorumApiFactory(connection) { License = license };
		}

		public string ConnectionString { get; }

		public QuorumApiFactory Api { get; private set; }

		public static async Task<LicensedHost> StartAsync(string prefix, ServerLicenseEnvironment license)
		{
			var host = new LicensedHost(await PostgresServer.CreateDatabaseAsync(prefix), license);
			await host.Api.StartAsync();
			return host;
		}

		public async Task RestartAsync()
		{
			await Api.DisposeAsync();
			Api = new QuorumApiFactory(ConnectionString) { License = _license };
			await Api.StartAsync();
		}

		/// <summary>Session of the seed administrator (password already changed), signed by a browser with its seat.</summary>
		public async Task<string> AdminSessionAsync()
		{
			await TestData.EnsureAdminPasswordChangedAsync(Api);
			return await LoginAsync(TestSettings.AdminUserName, TestSettings.AdminPasswordChanged);
		}

		/// <summary>Session of a new user with <paramref name="role"/>.</summary>
		public async Task<string> SessionAsync(string userName, string role)
		{
			await Api.WithDbAsync(db => TestData.UserAsync(db, userName, null, TestData.DefaultPassword, role));
			return await LoginAsync(userName, TestData.DefaultPassword);
		}

		private async Task<string> LoginAsync(string userName, string password)
		{
			var machineId = BrowserId + "-session";
			if (!_paired)
			{
				var paired = await _browser.SendAsync(Api.CreateClient(), HttpMethod.Post, "/api/License/activate",
					new { activationKey = FakeBassline.ValidKey, machineId });
				Assert.True(paired.IsSuccessStatusCode, await paired.Content.ReadAsStringAsync());
				_paired = true;
			}
			var response = await _browser.SendAsync(Api.CreateClient(), HttpMethod.Post, "/api/auth/login",
				new LoginRequest { UserName = userName, Password = password, MachineId = machineId }, userName);
			Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
			return (await response.Content.ReadFromJsonAsync<LoginResponse>())!.AccessToken;
		}

		public async ValueTask DisposeAsync()
		{
			_browser.Dispose();
			await Api.DisposeAsync();
			await PostgresServer.DropDatabaseAsync(ConnectionString);
		}
	}
}
