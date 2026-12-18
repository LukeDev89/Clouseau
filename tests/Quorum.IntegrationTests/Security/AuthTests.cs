using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Quorum.Contracts.Security;
using Quorum.IntegrationTests.Infrastructure;
using Quorum.Model.Security;
using Quorum.Services.Settings;
using Quorum.Testing;

namespace Quorum.IntegrationTests.Security;

[Collection(ApiCollection.Name)]
public partial class AuthTests(ApiFixture fixture)
{
	private readonly QuorumApiFactory _api = fixture.Api;

	private static LoginRequest Login(string user, string password, bool remember = false) =>
		new() { UserName = user, Password = password, RememberMe = remember, MachineId = TestSettings.MachineId };

	[Fact]
	public async Task Login_returns_tokens_permissions_and_user()
	{
		var user = await _api.WithDbAsync(db => TestData.UserAsync(db, roles: QuorumPermissions.Roles.ProjectManager));
		var response = await _api.Anonymous().PostAsJsonAsync("/api/auth/login", Login(user.UserName.ToUpperInvariant(), TestData.DefaultPassword));
		Assert.Equal(HttpStatusCode.OK, response.StatusCode);
		var login = (await response.Content.ReadFromJsonAsync<LoginResponse>())!;
		Assert.False(string.IsNullOrEmpty(login.AccessToken));
		Assert.False(string.IsNullOrEmpty(login.RefreshToken));
		Assert.Equal(user.Id, login.User.Id);
		Assert.Contains(QuorumPermissions.TimeTracking.Approve, login.User.Permissions);
		Assert.Contains(QuorumPermissions.Roles.ProjectManager, login.User.Roles);
		Assert.False(login.User.MustChangePassword);
	}

	[Fact]
	public async Task Wrong_password_returns_401_with_remaining_attempts()
	{
		var user = await _api.WithDbAsync(db => TestData.UserAsync(db));
		var response = await _api.Anonymous().PostAsJsonAsync("/api/auth/login", Login(user.UserName, "otra-cosa-1"));
		var (status, code, body) = await Problems.ReadAsync(response);
		Assert.Equal(HttpStatusCode.Unauthorized, status);
		Assert.Equal("auth.invalidCredentialsWithAttempts", code);
		Assert.Equal("4", body.GetProperty("args")[0].GetString());
	}

	[Fact]
	public async Task Unknown_user_gets_the_same_answer_without_revealing_anything()
	{
		var response = await _api.Anonymous().PostAsJsonAsync("/api/auth/login", Login("no-existe", "algo12345"));
		await Problems.AssertProblemAsync(response, HttpStatusCode.Unauthorized, "auth.invalidCredentials");
	}

	[Fact]
	public async Task Five_failed_attempts_lock_and_the_lockout_expires()
	{
		var user = await _api.WithDbAsync(db => TestData.UserAsync(db));
		var client = _api.Anonymous();
		for (var i = 0; i < 4; i++)
			await client.PostAsJsonAsync("/api/auth/login", Login(user.UserName, "mala12345"));
		await Problems.AssertProblemAsync(await client.PostAsJsonAsync("/api/auth/login", Login(user.UserName, "mala12345")), HttpStatusCode.Unauthorized, "auth.locked");

		// Locked: not even with the correct password.
		await Problems.AssertProblemAsync(await client.PostAsJsonAsync("/api/auth/login", Login(user.UserName, TestData.DefaultPassword)), HttpStatusCode.Unauthorized, "auth.locked");

		// The JWT is validated by the real clock: the test clock goes back so the other tests are not affected.
		_api.Clock.Advance(TimeSpan.FromMinutes(16));
		try
		{
			var ok = await client.PostAsJsonAsync("/api/auth/login", Login(user.UserName, TestData.DefaultPassword));
			Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
		}
		finally
		{
			_api.Clock.Advance(TimeSpan.FromMinutes(-16));
		}
	}

	[Fact]
	public async Task Refresh_rotates_the_token_and_reuse_closes_the_session()
	{
		var user = await _api.WithDbAsync(db => TestData.UserAsync(db));
		var (_, login) = await _api.LoginAsync(user.UserName, TestData.DefaultPassword, rememberMe: true);
		var client = _api.Anonymous();

		var refreshed = await client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest { RefreshToken = login.RefreshToken, MachineId = TestSettings.MachineId });
		Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
		var second = (await refreshed.Content.ReadFromJsonAsync<LoginResponse>())!;
		Assert.NotEqual(login.RefreshToken, second.RefreshToken);

		// The old token shows up again: the whole session is revoked.
		var reuse = await client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest { RefreshToken = login.RefreshToken, MachineId = TestSettings.MachineId });
		Assert.Equal(HttpStatusCode.Unauthorized, reuse.StatusCode);
		var afterReuse = await client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest { RefreshToken = second.RefreshToken, MachineId = TestSettings.MachineId });
		Assert.Equal(HttpStatusCode.Unauthorized, afterReuse.StatusCode);

		// And that session's JWT stops being valid.
		var withJwt = _api.Anonymous();
		withJwt.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", second.AccessToken);
		Assert.Equal(HttpStatusCode.Unauthorized, (await withJwt.GetAsync("/api/auth/me")).StatusCode);
	}

	[Fact]
	public async Task Logout_revokes_the_jwt_and_the_refresh_token()
	{
		var user = await _api.WithDbAsync(db => TestData.UserAsync(db));
		var (client, login) = await _api.LoginAsync(user.UserName, TestData.DefaultPassword);
		Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/me")).StatusCode);

		var logout = await client.PostAsJsonAsync("/api/auth/logout", new LogoutRequest { RefreshToken = login.RefreshToken });
		Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
		Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
		var refresh = await _api.Anonymous().PostAsJsonAsync("/api/auth/refresh", new RefreshRequest { RefreshToken = login.RefreshToken, MachineId = TestSettings.MachineId });
		Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
	}

	[Fact]
	public async Task Without_token_api_returns_401_and_without_permission_403()
	{
		Assert.Equal(HttpStatusCode.Unauthorized, (await _api.Anonymous().GetAsync("/api/system/users")).StatusCode);

		var user = await _api.WithDbAsync(db => TestData.UserAsync(db, roles: QuorumPermissions.Roles.Collaborator));
		var (client, _) = await _api.LoginAsync(user.UserName, TestData.DefaultPassword);
		Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/system/users")).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/system/audit")).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync("/api/system/company", new { name = "X" })).StatusCode);
		// What any user can read.
		Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/system/company")).StatusCode);
		Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/notifications/summary")).StatusCode);
	}

	[Fact]
	public async Task With_initial_password_the_user_can_only_change_it()
	{
		var userName = TestData.Unique("nuevo");
		await _api.WithDbAsync(async db =>
		{
			var u = await TestData.UserAsync(db, userName, roles: QuorumPermissions.Roles.Administrator);
			u.MustChangePassword = true;
			await db.SaveChangesAsync();
		});
		var (client, login) = await _api.LoginAsync(userName, TestData.DefaultPassword);
		Assert.True(login.User.MustChangePassword);
		await Problems.AssertProblemAsync(await client.GetAsync("/api/system/users"), HttpStatusCode.Forbidden, "auth.mustChangePassword");

		var change = await client.PostAsJsonAsync("/api/auth/change-password", new ChangePasswordRequest { CurrentPassword = TestData.DefaultPassword, NewPassword = "Nueva2026clave" });
		Assert.Equal(HttpStatusCode.NoContent, change.StatusCode);

		// The refresh returns a JWT without the flag and the API now responds.
		var refreshed = await _api.Anonymous().PostAsJsonAsync("/api/auth/refresh", new RefreshRequest { RefreshToken = login.RefreshToken, MachineId = TestSettings.MachineId });
		var renewed = (await refreshed.Content.ReadFromJsonAsync<LoginResponse>())!;
		Assert.False(renewed.User.MustChangePassword);
		client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", renewed.AccessToken);
		Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/system/users")).StatusCode);
	}

	[Fact]
	public async Task Weak_new_password_is_rejected_with_400()
	{
		var user = await _api.WithDbAsync(db => TestData.UserAsync(db));
		var (client, _) = await _api.LoginAsync(user.UserName, TestData.DefaultPassword);
		var response = await client.PostAsJsonAsync("/api/auth/change-password", new ChangePasswordRequest { CurrentPassword = TestData.DefaultPassword, NewPassword = "corta" });
		await Problems.AssertProblemAsync(response, HttpStatusCode.BadRequest, "auth.weakPassword");
	}

	[Fact]
	public async Task Recover_password_by_mail_and_reset_it()
	{
		var user = await _api.WithDbAsync(db => TestData.UserAsync(db));
		var forgot = await _api.Anonymous().PostAsJsonAsync("/api/auth/forgot-password", new ForgotPasswordRequest { UserNameOrEmail = user.Email! });
		Assert.Equal(HttpStatusCode.NoContent, forgot.StatusCode);

		// An unknown user gets the same response.
		Assert.Equal(HttpStatusCode.NoContent, (await _api.Anonymous().PostAsJsonAsync("/api/auth/forgot-password", new ForgotPasswordRequest { UserNameOrEmail = "nadie@x.test" })).StatusCode);

		await using (var scope = _api.Services.CreateAsyncScope())
			await scope.ServiceProvider.GetRequiredService<IMailOutboxProcessor>().ProcessPendingAsync();
		var mail = _api.Mail.Sent.Last(m => m.To.Any(t => t.Address == user.Email));
		var token = TokenRegex().Match(mail.HtmlBody ?? string.Empty).Groups[1].Value;
		Assert.False(string.IsNullOrEmpty(token));

		var reset = await _api.Anonymous().PostAsJsonAsync("/api/auth/reset-password", new ResetPasswordRequest { Token = WebUtility.UrlDecode(token), NewPassword = "Restablecida2026" });
		Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
		var (_, login) = await _api.LoginAsync(user.UserName, "Restablecida2026");
		Assert.Equal(user.Id, login.User.Id);

		// The link works only once.
		var again = await _api.Anonymous().PostAsJsonAsync("/api/auth/reset-password", new ResetPasswordRequest { Token = WebUtility.UrlDecode(token), NewPassword = "OtraVez2026x" });
		await Problems.AssertProblemAsync(again, HttpStatusCode.BadRequest, "auth.invalidRecoveryToken");
	}

	[Fact]
	public async Task Own_sessions_are_listed_and_closed()
	{
		var user = await _api.WithDbAsync(db => TestData.UserAsync(db));
		var (client, _) = await _api.LoginAsync(user.UserName, TestData.DefaultPassword);
		var (other, _) = await _api.LoginAsync(user.UserName, TestData.DefaultPassword);
		var sessions = (await client.GetFromJsonAsync<List<SessionDto>>("/api/auth/sessions"))!;
		Assert.Equal(2, sessions.Count);
		var otherSession = sessions.Single(s => !s.IsCurrent);
		Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/auth/sessions/{otherSession.Id}")).StatusCode);
		Assert.Equal(HttpStatusCode.Unauthorized, (await other.GetAsync("/api/auth/me")).StatusCode);
		Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/me")).StatusCode);
	}

	[GeneratedRegex("token=([^\"&<\\s]+)")]
	private static partial Regex TokenRegex();
}
