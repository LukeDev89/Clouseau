using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Quorum.Contracts.Security;
using Quorum.Model.Clients;
using Quorum.Model.Inventory;
using Quorum.Testing;
using Quorum.UiE2E.Infrastructure;
using static Microsoft.Playwright.Assertions;

namespace Quorum.UiE2E.Shell;

/// <summary>
/// A user that is not a person (the seed administrator, a service account) only manages: it does not see "my hours", "my equipment" or
/// any other personal section, and nothing it can reach fails (no error snackbar, no 4xx/5xx from the API, no unhandled Blazor error).
/// </summary>
[Collection(UiCollection.Name)]
public class NoPersonUserTests(UiFixture fixture)
{
	private static readonly string[] PersonalRoutes = ["/hours", "/inventory/my-equipment"];

	private static async Task SignInAsync(IPage page, string user)
	{
		await page.GotoAsync("/login");
		await page.Locator("#user").FillAsync(user);
		await page.Locator("#password").FillAsync(TestData.DefaultPassword);
		await page.GetByTestId("login-login").ClickAsync();
		await Expect(page).ToHaveURLAsync(new Regex("/$"));
		await Expect(page.Locator("nav.q-nav")).ToBeVisibleAsync();
	}

	/// <summary>Collects every failure the user would see or that the page swallows: API errors, console errors and the Blazor error bar.</summary>
	private sealed class ErrorWatch
	{
		private readonly List<string> _errors = [];
		public string Route { get; set; } = "/";

		public ErrorWatch(IPage page)
		{
			page.Response += (_, r) =>
			{
				if (r.Status >= 400 && new Uri(r.Url).AbsolutePath.StartsWith("/api/", StringComparison.OrdinalIgnoreCase))
					Add($"{r.Request.Method} {new Uri(r.Url).PathAndQuery} -> {r.Status}");
			};
			page.Console += (_, m) =>
			{
				// "Failed to load resource" repeats a failed request (the API ones are counted above); the Bassline shell checks for
				// updates against its public server, which a test run cannot reach.
				if (m.Type == "error" && !m.Text.StartsWith("Failed to load resource", StringComparison.Ordinal)
					&& !m.Text.Contains("/api/releases/", StringComparison.Ordinal))
					Add("console: " + m.Text);
			};
			page.PageError += (_, e) => Add("page error: " + e);
		}

		private void Add(string error)
		{
			lock (_errors)
				_errors.Add($"[{Route}] {error}");
		}

		public async Task CheckAsync(IPage page)
		{
			if (await page.Locator("#blazor-error-ui").IsVisibleAsync())
				Add("#blazor-error-ui visible");
			foreach (var snack in await page.Locator(".mud-snackbar.mud-alert-filled-error, .mud-snackbar .mud-alert-filled-error").AllInnerTextsAsync())
				Add("error snackbar: " + snack);
		}

		public IReadOnlyList<string> Errors
		{
			get
			{
				lock (_errors)
					return [.. _errors];
			}
		}
	}

	private static async Task SettleAsync(IPage page)
	{
		await page.Locator(".q-topbar").WaitForAsync();
		try
		{
			await page.WaitForLoadStateAsync(LoadState.NetworkIdle, new() { Timeout = 4_000 });
		}
		catch (TimeoutException)
		{
			// The notifications hub keeps a connection open.
		}
		try
		{
			await page.WaitForFunctionAsync("() => !document.querySelector('.q-loading, .mud-skeleton, .mud-table-loading, .mud-progress-circular')", null, new() { Timeout = 10_000 });
		}
		catch (TimeoutException)
		{
			// Something keeps loading: the API and console errors say why.
		}
		await page.WaitForTimeoutAsync(300);
	}

	private static async Task VisitAsync(IPage page, ErrorWatch watch, string route)
	{
		watch.Route = route;
		await page.GotoAsync(route);
		await SettleAsync(page);
		await watch.CheckAsync(page);
		var tabs = page.Locator("main [role='tab']");
		var count = await tabs.CountAsync();
		for (var i = 0; i < count; i++)
		{
			var tab = tabs.Nth(i);
			if (!await tab.IsVisibleAsync() || await tab.GetAttributeAsync("aria-disabled") == "true")
				continue;
			watch.Route = $"{route} (tab {(await tab.InnerTextAsync()).Trim()})";
			await tab.ClickAsync();
			await SettleAsync(page);
			await watch.CheckAsync(page);
		}
	}

	[Fact]
	public async Task Admin_without_person_only_sees_management_and_nothing_fails()
	{
		var userName = TestData.Unique("adminsp");
		var ids = await fixture.Api.WithDbAsync(async db =>
		{
			await TestData.UserAsync(db, userName, roles: QuorumPermissions.Roles.Administrator);
			var person = await TestData.PersonAsync(db);
			var project = await TestData.ProjectAsync(db, person.Id, person.Id);
			var client = new Client { Name = TestData.Unique("Cliente") };
			var asset = new Asset { Code = TestData.Unique("A").ToUpperInvariant(), Type = AssetType.Laptop, Brand = "Lenovo", Model = "T14" };
			db.AddRange(client, asset);
			await db.SaveChangesAsync();
			return (Person: person.Id, Project: project.Id, Client: client.Id, Asset: asset.Id);
		});

		var page = await fixture.NewPageAsync();
		var watch = new ErrorWatch(page);
		await SignInAsync(page, userName);
		await SettleAsync(page);
		await watch.CheckAsync(page);

		var menu = page.Locator("nav.q-nav");
		// Every route of its menu (with the settings group open), its tabs, the user menu and the details of what it manages.
		await menu.GetByRole(AriaRole.Button, new() { Name = "Configuración" }).ClickAsync();
		var routes = (await menu.Locator("a.q-nav-item").EvaluateAllAsync<string[]>("els => els.map(e => e.getAttribute('href'))")).ToList();
		Assert.Contains("/settings/company", routes);
		routes.AddRange(["/settings", "/profile/notifications", "/change-password", $"/people/{ids.Person}", $"/projects/{ids.Project}",
			$"/clients/{ids.Client}", $"/inventory/assets/{ids.Asset}", $"/feedback/people/{ids.Person}", $"/reports/rag/{ids.Project}",
			"/reports/hours", "/reports/costs", "/reports/profitability", "/reports/rag", "/reports/service-report", "/settings/boards/internal-tasks"]);
		foreach (var route in routes.Distinct())
			await VisitAsync(page, watch, route);
		Assert.True(watch.Errors.Count == 0, string.Join(Environment.NewLine, watch.Errors));

		// The personal sections are not in the menu; the management ones are.
		foreach (var personal in PersonalRoutes)
			await Expect(menu.Locator($"a[href='{personal}']")).ToHaveCountAsync(0);
		await Expect(menu.Locator("a[href='/hours/closing']")).ToBeVisibleAsync();
		await Expect(menu.Locator("a[href='/people']")).ToBeVisibleAsync();
		await page.GetByTestId("avatar").ClickAsync();
		await Expect(page.Locator(".mud-menu-item[href='/profile']")).ToHaveCountAsync(0);
		await page.Keyboard.PressAsync("Escape");

		// A personal route by direct URL says why there is nothing, without calling the API.
		foreach (var personal in PersonalRoutes.Append("/profile"))
		{
			watch.Route = personal;
			await page.GotoAsync(personal);
			await Expect(page.GetByTestId("no-person")).ToBeVisibleAsync();
			await watch.CheckAsync(page);
		}

		Assert.True(watch.Errors.Count == 0, string.Join(Environment.NewLine, watch.Errors));
	}

	[Fact]
	public async Task Collaborator_with_person_keeps_the_personal_sections()
	{
		var user = await fixture.Api.WithDbAsync(async db => (await TestData.PersonWithUserAsync(db)).User);
		var page = await fixture.NewPageAsync();
		var watch = new ErrorWatch(page);
		await SignInAsync(page, user.UserName);

		var menu = page.Locator("nav.q-nav");
		foreach (var personal in PersonalRoutes)
			await Expect(menu.Locator($"a[href='{personal}']")).ToBeVisibleAsync();
		await Expect(page.GetByTestId("MyWeekHome")).ToBeVisibleAsync();
		await Expect(page.GetByTestId("my-week-hours")).ToBeVisibleAsync();

		foreach (var route in new[] { "/hours", "/inventory/my-equipment", "/profile", "/absences" })
		{
			await VisitAsync(page, watch, route);
			await Expect(page.GetByTestId("no-person")).ToHaveCountAsync(0);
		}
		Assert.True(watch.Errors.Count == 0, string.Join(Environment.NewLine, watch.Errors));
	}
}
