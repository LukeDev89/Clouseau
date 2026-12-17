using Microsoft.Playwright;
using Quorum.Testing;
using Quorum.UiE2E.Infrastructure;
using static Microsoft.Playwright.Assertions;

namespace Quorum.UiE2E.Shell;

/// <summary>
/// The server license seen from the browser, with the real license of Quorum.Api (no development bypass) against a fake Bassline. Rule of the
/// product: if the server license is not valid (not activated, expired, suspended or revoked) nobody signs in, not even the system administrator.
/// The web stays on the license screen of the SDK (BasslineAppShell) asking for the activation or the renewal and never shows the login; the
/// key is entered on that screen without a session (on the server itself: the test browser runs on the same computer). The same when the
/// license falls with a session open (quiet app, navigating) or after signing out; when it is activated or renewed, the web comes back.
/// </summary>
[Collection(LicenseUiCollection.Name)]
public sealed class ServerLicenseUiTests(LicenseUiFixture fixture) : IAsyncLifetime
{
	private const string AdminNotice = "nadie puede iniciar sesión, ni el administrador, hasta que se active o se renueve. Ingresá la clave de la licencia acá, en el equipo servidor";

	/// <summary>Suspended: the key does not solve it, only Bassline lifting the suspension.</summary>
	private const string SuspendedAdminNotice = "nadie puede iniciar sesión, ni el administrador, hasta que Bassline la rehabilite. Tocá Reintentar cuando lo haga.";

	private readonly QuorumApiFactory _api = fixture.Api;

	public Task InitializeAsync() => _api.RestoreServerLicenseAsync();

	public Task DisposeAsync() => _api.RestoreServerLicenseAsync();

	[Theory]
	[InlineData(ServerLicenseCase.NotActivated, "server_not_licensed")]
	[InlineData(ServerLicenseCase.Expired, "expired")]
	[InlineData(ServerLicenseCase.Suspended, "suspended_unpaid")]
	[InlineData(ServerLicenseCase.Revoked, "revoked")]
	public async Task Without_a_valid_server_license_the_web_shows_the_sdk_license_screen_and_never_the_login(ServerLicenseCase state, string status)
	{
		await _api.BreakServerLicenseAsync(state);
		var page = await fixture.NewPageAsync();

		// Every route of the web, the login and the password recovery included, ends on the license screen.
		foreach (var route in new[] { "/", "/login", "/forgot-password", "/reset-password?token=abc", "/change-password", "/hours" })
		{
			await page.GotoAsync(route);
			await LicenseUi.SkipSplashAsync(page);
			await ExpectServerLicenseScreenAsync(page, status);
		}

		// Only a license that Bassline did not suspend is resolved with the key (activation or renewal of the server license).
		if (state == ServerLicenseCase.Suspended)
		{
			await Expect(LicenseUi.ActivateWithKeyButton(page)).ToHaveCountAsync(0);
			await Expect(LicenseUi.RetryButton(page)).ToHaveCountAsync(1);
			// Bassline lifts the suspension (the invoice was paid): «Reintentar» validates again. This browser has no seat yet: it asks for the key.
			await _api.RestoreServerLicenseAsync();
			await LicenseUi.RetryButton(page).ClickAsync();
		}
		else
		{
			await Expect(LicenseUi.ActivateWithKeyButton(page)).ToHaveCountAsync(1);
			await Expect(LicenseUi.RetryButton(page)).ToHaveCountAsync(1);
			await LicenseUi.ActivateWithKeyButton(page).ClickAsync();
		}

		// The key, without a session and from the server itself: it activates or renews the server license and gives this browser its seat.
		await OpenKeyFormAsync(page);
		await LicenseUi.EnterKeyAsync(page);
		await LicenseUi.SkipSuccessCardAsync(page);
		await Expect(page.Locator(LicenseUi.LoginUser)).ToBeVisibleAsync(new() { Timeout = 60_000 });
		Assert.True(_api.LicenseState.IsValid);
		await SignInAsAdminAsync(page);
		await page.Context.CloseAsync();
	}

	[Fact]
	public async Task License_revoked_with_the_admin_session_open_and_the_app_quiet_shows_the_license_screen_and_the_key_brings_the_app_back()
	{
		var page = await AdminInTheAppAsync();

		await _api.BreakServerLicenseAsync(ServerLicenseCase.Revoked);
		// Nobody touches the page: the SDK watcher reads the server status and the license screen replaces the app.
		await ExpectServerLicenseScreenAsync(page, "revoked", timeoutMs: (LicenseUiFixture.WatchSeconds + 30) * 1000);
		await Expect(page.Locator("nav.q-nav")).ToHaveCountAsync(0);

		// Bassline reactivated it: the key on the license screen (no other session needed) and the app comes back with the same session.
		await LicenseUi.ActivateWithKeyButton(page).ClickAsync();
		await LicenseUi.EnterKeyAsync(page);
		await LicenseUi.SkipSuccessCardAsync(page);
		await Expect(page.Locator("nav.q-nav")).ToBeVisibleAsync(new() { Timeout = 60_000 });
		Assert.True(_api.LicenseState.IsValid);
		await page.Context.CloseAsync();
	}

	[Fact]
	public async Task Server_license_deleted_with_the_admin_session_open_asks_for_the_activation_on_the_license_screen()
	{
		var page = await AdminInTheAppAsync();

		await _api.BreakServerLicenseAsync(ServerLicenseCase.NotActivated);
		await ExpectServerLicenseScreenAsync(page, "server_not_licensed", timeoutMs: (LicenseUiFixture.WatchSeconds + 30) * 1000);

		await LicenseUi.ActivateWithKeyButton(page).ClickAsync();
		await LicenseUi.EnterKeyAsync(page);
		await LicenseUi.SkipSuccessCardAsync(page);
		await Expect(page.Locator("nav.q-nav")).ToBeVisibleAsync(new() { Timeout = 60_000 });
		Assert.True(_api.LicenseState.IsValid);
		await page.Context.CloseAsync();
	}

	[Fact]
	public async Task License_expired_while_the_admin_navigates_shows_the_license_screen_and_comes_back_when_renewed()
	{
		// Without the watcher: the request the navigation makes to the API (503) is what reveals the loss.
		var page = await AdminInTheAppAsync(watchSeconds: 0);

		await _api.BreakServerLicenseAsync(ServerLicenseCase.Expired);
		await page.Locator("nav.q-nav a[href='/hours/closing']").ClickAsync();
		await ExpectServerLicenseScreenAsync(page, "expired");
		await Expect(page.Locator("nav.q-nav")).ToHaveCountAsync(0);

		// Bassline renewed it: «Reintentar» validates again and the app comes back with the session.
		await _api.RestoreServerLicenseAsync();
		await LicenseUi.RetryButton(page).ClickAsync();
		await LicenseUi.SkipSuccessCardAsync(page);
		await Expect(page.Locator("nav.q-nav")).ToBeVisibleAsync(new() { Timeout = 60_000 });
		await page.Context.CloseAsync();
	}

	[Fact]
	public async Task License_suspended_after_signing_out_replaces_the_login_with_the_license_screen()
	{
		var page = await AdminInTheAppAsync();
		await page.GetByTestId("avatar").ClickAsync();
		await page.GetByTestId("logout").ClickAsync();
		await Expect(page.Locator(LicenseUi.LoginUser)).ToBeVisibleAsync();

		await _api.BreakServerLicenseAsync(ServerLicenseCase.Suspended);
		// The login page was on screen: the watcher replaces it with the license screen, without anyone touching it.
		await ExpectServerLicenseScreenAsync(page, "suspended_unpaid", timeoutMs: (LicenseUiFixture.WatchSeconds + 30) * 1000);
		await Expect(LicenseUi.ActivateWithKeyButton(page)).ToHaveCountAsync(0);

		// Bassline lifts the suspension: «Reintentar» and the login is back (there is no session).
		await _api.RestoreServerLicenseAsync();
		await LicenseUi.RetryButton(page).ClickAsync();
		await LicenseUi.SkipSuccessCardAsync(page);
		await Expect(page.Locator(LicenseUi.LoginUser)).ToBeVisibleAsync(new() { Timeout = 60_000 });
		await SignInAsAdminAsync(page);
		await page.Context.CloseAsync();
	}

	/// <summary>The license screen of the SDK because of the SERVER license: the code of the state, the notice and no login.</summary>
	private static async Task ExpectServerLicenseScreenAsync(IPage page, string status, int timeoutMs = 60_000)
	{
		var panel = LicenseUi.Panel(page);
		await Expect(panel).ToHaveAttributeAsync("data-scope", "server", new() { Timeout = timeoutMs });
		await Expect(panel).ToHaveAttributeAsync("data-status", status);
		await Expect(panel.Locator("[data-field=server-admin]")).ToContainTextAsync(status == "suspended_unpaid" ? SuspendedAdminNotice : AdminNotice);
		await Expect(page.Locator(LicenseUi.LoginUser)).ToHaveCountAsync(0);
		await Expect(page.Locator("#password")).ToHaveCountAsync(0);
	}

	[Fact]
	public async Task The_admin_opens_the_license_status_from_the_user_menu_and_writes_to_Bassline_support_through_the_server()
	{
		var page = await AdminInTheAppAsync();

		// «Licencia» in the user menu: the generic license screen of the SDK, with the valid license of the server.
		await page.GetByTestId("avatar").ClickAsync();
		await page.GetByTestId("license-status").ClickAsync();
		await Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/license/status"));
		await Expect(LicenseUi.Panel(page)).ToBeVisibleAsync();

		// Contact with Bassline: the SDK page (/license/support, linked from the license status) posts to the relay of the SDK in Quorum.Api and
		// the server sends it with its license (the browser never calls Bassline).
		var bassline = new List<string>();
		page.Request += (_, r) =>
		{
			if (r.Url.Contains("/api/feedback", StringComparison.OrdinalIgnoreCase))
				bassline.Add(r.Url);
		};
		var before = fixture.License.Bassline.Feedback.Count;
		await page.GetByTestId("bassline-write-support").ClickAsync();
		await Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/license/support"));
		await Expect(page.GetByTestId("bassline-support-name")).Not.ToHaveValueAsync(string.Empty);
		await page.GetByTestId("bassline-support-email").FillAsync("admin@quorum.test");
		await page.GetByTestId("bassline-support-subject").FillAsync("Consulta desde la interfaz");
		await page.GetByTestId("bassline-support-body").FillAsync("Necesitamos ayuda con la licencia del servidor.");
		await page.GetByTestId("bassline-support-send").ClickAsync();
		await Expect(page.GetByTestId("bassline-support-sent")).ToBeVisibleAsync();
		Assert.Equal(before + 1, fixture.License.Bassline.Feedback.Count);
		Assert.Contains(fixture.License.Bassline.Feedback, f => f["subject"]?.GetValue<string>() == "Consulta desde la interfaz");
		Assert.Empty(bassline);
	}

	/// <summary>A new browser: takes its seat with the key, signs in as the administrator and stays on the home page.</summary>
	private async Task<IPage> AdminInTheAppAsync(int watchSeconds = LicenseUiFixture.WatchSeconds)
	{
		var page = await fixture.NewPageAsync(watchSeconds);
		await page.GotoAsync("/");
		await LicenseUi.SkipSplashAsync(page);
		await OpenKeyFormAsync(page);
		await LicenseUi.EnterKeyAsync(page);
		await LicenseUi.SkipSuccessCardAsync(page);
		await Expect(page.Locator(LicenseUi.LoginUser)).ToBeVisibleAsync(new() { Timeout = 60_000 });
		await SignInAsAdminAsync(page);
		return page;
	}

	/// <summary>A browser without a seat sees the license screen with «Activar con una licencia» (or the key form already open).</summary>
	private static async Task OpenKeyFormAsync(IPage page)
	{
		var activateWithKey = LicenseUi.ActivateWithKeyButton(page);
		await page.Locator(LicenseUi.KeySegments).First.Or(activateWithKey).First.WaitForAsync(new() { Timeout = 60_000 });
		if (await page.Locator(LicenseUi.KeySegments).CountAsync() == 0)
			await activateWithKey.ClickAsync();
	}

	private static async Task SignInAsAdminAsync(IPage page)
	{
		await page.Locator(LicenseUi.LoginUser).FillAsync(TestSettings.AdminUserName);
		await page.Locator("#password").FillAsync(TestSettings.AdminPasswordChanged);
		await page.GetByTestId("login-login").ClickAsync();
		await Expect(page.Locator("nav.q-nav")).ToBeVisibleAsync(new() { Timeout = 60_000 });
	}
}
