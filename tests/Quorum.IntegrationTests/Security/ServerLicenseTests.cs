using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Quorum.Contracts.Security;
using Quorum.Model.Security;
using Quorum.Services.Security;
using Quorum.Services.Settings;
using Quorum.Testing;

namespace Quorum.IntegrationTests.Security;

/// <summary>
/// Quorum.Api with its real server license (no development bypass) against a fake Bassline. Rule of the product: if the server license is not
/// valid (not activated, expired, suspended or revoked) nobody signs in, not even the system administrator. Every path that gives or keeps a
/// session (login, refresh, required password change of the seed admin, password recovery, the API with an open session and the real time hub)
/// answers 503; the web stays on the license screen of the SDK until the license is activated or renewed, which needs no session.
/// </summary>
public sealed class ServerLicenseFixture : IAsyncLifetime
{
	public const string BrowserId = "it-license-browser-0001";

	public QuorumApiFactory Api { get; private set; } = null!;
	public ServerLicenseEnvironment License { get; private set; } = null!;
	public TestDevice Browser { get; } = new(BrowserId);

	public async Task InitializeAsync()
	{
		License = await ServerLicenseEnvironment.CreateAsync();
		var connection = await PostgresServer.CreateDatabaseAsync("quorum_license");
		Api = new QuorumApiFactory(connection) { License = License };
		await Api.StartAsync();
		// New installation: without a license; the server activates it from the server itself and the test browser takes its seat.
		Assert.False(Api.LicenseState.IsValid);
		await Api.ActivateServerAsync();
		var paired = await Browser.SendAsync(Api.CreateClient(), HttpMethod.Post, "/api/License/activate",
			new { activationKey = FakeBassline.ValidKey, machineId = BrowserId });
		Assert.True(paired.IsSuccessStatusCode, await paired.Content.ReadAsStringAsync());
	}

	/// <summary>Login as the web does: signed by the browser that has the seat.</summary>
	public Task<HttpResponseMessage> LoginAsync(string userName, string password, bool rememberMe = true) =>
		Browser.SendAsync(Api.CreateClient(), HttpMethod.Post, "/api/auth/login",
			new LoginRequest { UserName = userName, Password = password, RememberMe = rememberMe, MachineId = BrowserId }, userName);

	public Task<HttpResponseMessage> RefreshAsync(string refreshToken) =>
		Browser.SendAsync(Api.CreateClient(), HttpMethod.Post, "/api/auth/refresh", new RefreshRequest { RefreshToken = refreshToken, MachineId = BrowserId });

	public async Task DisposeAsync()
	{
		Browser.Dispose();
		await Api.DisposeAsync();
		await PostgresServer.DropDatabaseAsync(Api.ConnectionString);
		await License.DisposeAsync();
	}
}

[CollectionDefinition(Name)]
public sealed class ServerLicenseCollection : ICollectionFixture<ServerLicenseFixture>
{
	public const string Name = "server-license";
}

[Collection(ServerLicenseCollection.Name)]
public sealed class ServerLicenseTests(ServerLicenseFixture fixture)
{
	private readonly QuorumApiFactory _api = fixture.Api;

	[Theory]
	[InlineData(ServerLicenseCase.NotActivated)]
	[InlineData(ServerLicenseCase.Expired)]
	[InlineData(ServerLicenseCase.Suspended)]
	[InlineData(ServerLicenseCase.Revoked)]
	public async Task Without_a_valid_server_license_nobody_gets_a_session_not_even_the_administrator(ServerLicenseCase state)
	{
		await _api.RestoreServerLicenseAsync();

		// Sessions opened while the license was valid: the system administrator and a collaborator.
		await TestData.EnsureAdminPasswordChangedAsync(_api);
		var admin = await LoginOkAsync(TestSettings.AdminUserName, TestSettings.AdminPasswordChanged);
		var user = await _api.WithDbAsync(db => TestData.UserAsync(db));
		var collaborator = await LoginOkAsync(user.UserName, TestData.DefaultPassword);
		// A user with the required password change (like the seed admin on a new installation) and a pending recovery link.
		var mustChange = await _api.WithDbAsync(async db =>
		{
			var u = await TestData.UserAsync(db);
			u.MustChangePassword = true;
			await db.SaveChangesAsync();
			return u;
		});
		var mustChangeSession = await LoginOkAsync(mustChange.UserName, TestData.DefaultPassword);
		Assert.True(mustChangeSession.User.MustChangePassword);
		var resetToken = OpaqueTokens.Create();
		await _api.WithDbAsync(async db =>
		{
			db.Set<PasswordResetToken>().Add(new PasswordResetToken
			{
				UserId = user.Id,
				TokenHash = OpaqueTokens.Hash(resetToken),
				ExpiresAt = DateTimeOffset.UtcNow.AddHours(1),
			});
			await db.SaveChangesAsync();
		});

		await _api.BreakServerLicenseAsync(state);

		// The standard status (anonymous) says why: it is what the web reads to show the license screen.
		var status = await _api.CreateClient().GetFromJsonAsync<JsonElement>("/api/bassline/license/status");
		Assert.False(status.GetProperty("valid").GetBoolean());
		Assert.Equal(ServerLicenseControl.StatusCode(state), status.GetProperty("status").GetString());

		// Login: neither the administrator nor anyone else, signed by a browser with a seat or not.
		await AssertUnavailableAsync(await fixture.LoginAsync(TestSettings.AdminUserName, TestSettings.AdminPasswordChanged));
		await AssertUnavailableAsync(await fixture.LoginAsync(user.UserName, TestData.DefaultPassword));
		await AssertUnavailableAsync(await fixture.LoginAsync(mustChange.UserName, TestData.DefaultPassword));
		await AssertUnavailableAsync(await _api.CreateClient().PostAsJsonAsync("/api/auth/login",
			new LoginRequest { UserName = TestSettings.AdminUserName, Password = TestSettings.AdminPasswordChanged, MachineId = ServerLicenseFixture.BrowserId }));

		// Session renewal.
		await AssertUnavailableAsync(await fixture.RefreshAsync(admin.RefreshToken));
		await AssertUnavailableAsync(await fixture.RefreshAsync(collaborator.RefreshToken));

		// The open sessions can use nothing: the API, their own session and the required password change.
		await AssertUnavailableAsync(await Bearer(admin).GetAsync("/api/auth/me"));
		await AssertUnavailableAsync(await Bearer(admin).GetAsync("/api/system/company"));
		await AssertUnavailableAsync(await Bearer(admin).GetAsync("/api/auth/sessions"));
		await AssertUnavailableAsync(await Bearer(collaborator).GetAsync("/api/auth/me"));
		await AssertUnavailableAsync(await Bearer(mustChangeSession).PostAsJsonAsync("/api/auth/change-password",
			new ChangePasswordRequest { CurrentPassword = TestData.DefaultPassword, NewPassword = "Cambiada2026quorum" }));
		// The real time hub (notifications) does not accept connections either.
		await AssertUnavailableAsync(await Bearer(admin).PostAsync("/hubs/notifications/negotiate?negotiateVersion=1", null));

		// Password recovery: neither the request nor the use of a link already sent.
		await AssertUnavailableAsync(await _api.CreateClient().PostAsJsonAsync("/api/auth/forgot-password",
			new ForgotPasswordRequest { UserNameOrEmail = user.UserName }));
		await AssertUnavailableAsync(await _api.CreateClient().PostAsJsonAsync("/api/auth/reset-password",
			new ResetPasswordRequest { Token = resetToken, NewPassword = "Recuperada2026quorum" }));
		Assert.False(await _api.WithDbAsync(db => db.Set<PasswordResetToken>().AnyAsync(t => t.UserId == user.Id && t.UsedAt != null)));

		// Without a session the authorization goes first (401), as always.
		Assert.Equal(HttpStatusCode.Unauthorized, (await _api.CreateClient().GetAsync("/api/auth/me")).StatusCode);

		// Renewed or reactivated (or the key entered again on the server): everything comes back, the sessions included.
		await _api.RestoreServerLicenseAsync();
		Assert.Equal(HttpStatusCode.OK, (await Bearer(admin).GetAsync("/api/auth/me")).StatusCode);
		Assert.Equal(HttpStatusCode.OK, (await fixture.RefreshAsync(collaborator.RefreshToken)).StatusCode);
		await LoginOkAsync(TestSettings.AdminUserName, TestSettings.AdminPasswordChanged);
		Assert.Equal(HttpStatusCode.NoContent, (await _api.CreateClient().PostAsJsonAsync("/api/auth/reset-password",
			new ResetPasswordRequest { Token = resetToken, NewPassword = "Recuperada2026quorum" })).StatusCode);
	}

	[Fact]
	public async Task The_seed_administrator_of_a_new_installation_cannot_sign_in_until_the_server_license_is_activated()
	{
		await _api.RestoreServerLicenseAsync();
		// New installation: the seed admin with its initial password and the required change.
		await _api.WithDbAsync(async db =>
		{
			var seed = await db.Set<User>().FirstAsync(u => u.UserName == TestSettings.AdminUserName);
			seed.PasswordHash = PasswordHasher.Hash(TestSettings.AdminPassword);
			seed.MustChangePassword = true;
			await db.SaveChangesAsync();
		});
		await _api.BreakServerLicenseAsync(ServerLicenseCase.NotActivated);

		await AssertUnavailableAsync(await fixture.LoginAsync(TestSettings.AdminUserName, TestSettings.AdminPassword));

		// The activation needs no session: from the server itself (loopback) with the key.
		await _api.ActivateServerAsync();
		var login = await LoginOkAsync(TestSettings.AdminUserName, TestSettings.AdminPassword);
		Assert.True(login.User.MustChangePassword);
		await TestData.EnsureAdminPasswordChangedAsync(_api);
	}

	[Fact]
	public async Task The_first_activation_from_another_computer_without_a_session_is_refused()
	{
		await _api.RestoreServerLicenseAsync();
		await _api.BreakServerLicenseAsync(ServerLicenseCase.NotActivated);
		try
		{
			var remote = _api.CreateClient();
			remote.DefaultRequestHeaders.Add(QuorumApiFactory.RemoteIpHeader, "192.168.10.25");
			var response = await remote.PostAsJsonAsync("/api/License/server/activate", new { activationKey = FakeBassline.ValidKey });
			Assert.False(response.IsSuccessStatusCode);
			Assert.False(_api.LicenseState.IsValid);
		}
		finally
		{
			await _api.RestoreServerLicenseAsync();
		}
	}

	private HttpClient Bearer(LoginResponse session)
	{
		var client = _api.CreateClient();
		client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
		return client;
	}

	private async Task<LoginResponse> LoginOkAsync(string userName, string password)
	{
		var response = await fixture.LoginAsync(userName, password);
		Assert.True(response.StatusCode == HttpStatusCode.OK, $"Login of {userName}: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()} (challenge: {fixture.Browser.LastChallengeFailure})");
		return (await response.Content.ReadFromJsonAsync<LoginResponse>())!;
	}

	private static async Task AssertUnavailableAsync(HttpResponseMessage response)
	{
		var body = await response.Content.ReadAsStringAsync();
		Assert.True(response.StatusCode == HttpStatusCode.ServiceUnavailable,
			$"{response.RequestMessage?.Method} {response.RequestMessage?.RequestUri?.AbsolutePath}: expected 503 but got {(int)response.StatusCode} {body}");
	}
}
