using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Quorum.Testing;
using Quorum.UiE2E.Infrastructure;
using static Microsoft.Playwright.Assertions;

namespace Quorum.UiE2E.Shell;

[Collection(UiCollection.Name)]
public class ShellTests(UiFixture fixture)
{
	private static async Task SignInAsync(IPage page, string user, string password)
	{
		await page.GotoAsync("/login");
		await page.Locator("#user").FillAsync(user);
		await page.Locator("#password").FillAsync(password);
		await page.GetByTestId("login-login").ClickAsync();
	}

	[Fact]
	public async Task Without_session_redirects_to_login_and_rejects_invalid_credentials()
	{
		var page = await fixture.NewPageAsync();
		await page.GotoAsync("/projects");
		await Expect(page).ToHaveURLAsync(new Regex("/login"));

		await SignInAsync(page, "admin", "no-es-la-clave1");
		await Expect(page.GetByTestId("login-error")).ToBeVisibleAsync();
	}

	[Fact]
	public async Task Admin_logs_in_changes_the_initial_password_and_navigates_the_shell()
	{
		var userName = TestData.Unique("ui");
		await fixture.Api.WithDbAsync(async db =>
		{
			var user = await TestData.UserAsync(db, userName, roles: Quorum.Contracts.Security.QuorumPermissions.Roles.Administrator);
			user.DisplayName = "Ana Interfaz";
			user.MustChangePassword = true;
			await db.SaveChangesAsync();
		});

		var page = await fixture.NewPageAsync();
		await SignInAsync(page, userName, TestData.DefaultPassword);

		// With the initial password the shell leads to the required change.
		await Expect(page).ToHaveURLAsync(new Regex("/change-password"));
		await page.Locator("#actual").FillAsync(TestData.DefaultPassword);
		await page.Locator("#new").FillAsync("Interfaz2026x");
		await page.Locator("#repeat").FillAsync("Interfaz2026x");
		await page.GetByTestId("change-save").ClickAsync();

		// Home with the administrator's menu: everything it manages, but not "my hours" (this user is not a person).
		await Expect(page).ToHaveURLAsync(new Regex("/$"));
		var menu = page.Locator("nav.q-nav");
		await Expect(menu.Locator("a[href='/projects']")).ToBeVisibleAsync();
		await Expect(menu.Locator("a[href='/hours/closing']")).ToBeVisibleAsync();
		await Expect(menu.Locator("a[href='/hours']")).ToHaveCountAsync(0);
		await Expect(page.GetByTestId("avatar")).ToHaveTextAsync("AI");

		// A module still under construction.
		await menu.Locator("a[href='/projects']").ClickAsync();
		await Expect(page).ToHaveURLAsync(new Regex("/projects$"));
		await Expect(page.Locator(".q-topbar-title")).ToContainTextAsync("Proyectos");

		// Notification bell.
		await page.GetByTestId("notificationBell").ClickAsync();
		await Expect(page.Locator(".q-notif-popover")).ToBeVisibleAsync();
		await page.GetByTestId("notificationBell").ClickAsync();

		// Avatar menu.
		await page.GetByTestId("avatar").ClickAsync();
		await Expect(page.GetByText("Ana Interfaz")).ToBeVisibleAsync();
		await page.GetByTestId("avatar").ClickAsync();

		// Settings > Users (collapsible menu group).
		await menu.GetByRole(AriaRole.Button, new() { Name = "Configuración" }).ClickAsync();
		await menu.Locator("a[href='/settings/users']").ClickAsync();
		await Expect(page.Locator(".q-topbar-title")).ToContainTextAsync("Usuarios");
		await page.GetByPlaceholder("Buscar por usuario, nombre o correo").FillAsync(userName);
		await Expect(page.GetByRole(AriaRole.Cell, new() { Name = userName, Exact = true })).ToBeVisibleAsync();
	}

	[Fact]
	public async Task Collaborator_does_not_see_settings_in_menu()
	{
		var user = await fixture.Api.WithDbAsync(async db => (await TestData.PersonWithUserAsync(db)).User);
		var page = await fixture.NewPageAsync();
		await SignInAsync(page, user.UserName, TestData.DefaultPassword);
		await Expect(page).ToHaveURLAsync(new Regex("/$"));
		var menu = page.Locator("nav.q-nav");
		await Expect(menu.Locator("a[href='/hours']")).ToBeVisibleAsync();
		await Expect(menu.GetByText("Configuración")).ToHaveCountAsync(0);
		await Expect(menu.Locator("a[href='/clients']")).ToHaveCountAsync(0);
	}

	[Fact]
	public async Task Reloading_with_a_session_returns_to_the_same_page()
	{
		var user = await fixture.Api.WithDbAsync(async db => (await TestData.PersonWithUserAsync(db)).User);
		var page = await fixture.NewPageAsync();
		var console = new List<string>();
		page.Console += (_, m) => console.Add($"{m.Type}: {m.Text}");
		await SignInAsync(page, user.UserName, TestData.DefaultPassword);
		await Expect(page).ToHaveURLAsync(new Regex("/$"));
		await Expect(page.Locator("nav.q-nav")).ToBeVisibleAsync();

		await page.Locator("nav.q-nav a[href='/hours']").ClickAsync();
		await Expect(page).ToHaveURLAsync(new Regex("/hours$"));
		await Expect(page.Locator(".q-topbar-title")).ToBeVisibleAsync();

		// F5: the license is validated again (Bassline shell) and the app appears on the same page, with the session.
		await page.ReloadAsync();
		try
		{
			await Expect(page).ToHaveURLAsync(new Regex("/hours$"));
			await Expect(page.Locator("nav.q-nav")).ToBeVisibleAsync();
			await Expect(page.Locator(".q-topbar-title")).ToBeVisibleAsync();
		}
		catch (PlaywrightException)
		{
			Console.WriteLine(string.Join(Environment.NewLine, console));
			Console.WriteLine(await page.ContentAsync());
			throw;
		}

		// Reload on the home page.
		await page.GotoAsync("/");
		await Expect(page.Locator("nav.q-nav")).ToBeVisibleAsync();
		await page.ReloadAsync();
		await Expect(page.Locator("nav.q-nav")).ToBeVisibleAsync();
		await Expect(page).ToHaveURLAsync(new Regex("/$"));
	}
}
