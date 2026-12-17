using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using Quorum.DemoSeed;
using Quorum.Model.Absences;
using Quorum.Model.Security;
using Quorum.UiE2E.Infrastructure;
using static Microsoft.Playwright.Assertions;

namespace Quorum.UiE2E.UiAudit;

/// <summary>
/// Screenshots of every route, as administrator and as collaborator, at 1920x1080, 1366x768 and 390x844, over <see cref="DemoData"/>.
/// Only runs with <c>QUORUM_UI_CAPTURE=&lt;folder&gt;</c> (see docs/DISENO-UI.md, "Componentes de layout"):
/// <code>$env:QUORUM_UI_CAPTURE="docs/ui-audit/despues"; dotnet test tests/Quorum.UiE2E --filter FullyQualifiedName~UiAudit</code>
/// Files: &lt;folder&gt;/&lt;width&gt;/&lt;role&gt;-&lt;route&gt;.jpg.
/// </summary>
[Collection(UiAuditCollection.Name)]
public class ScreenCaptureTests(UiAuditFixture fixture)
{
	private static readonly (int Width, int Height)[] Viewports = [(1920, 1080), (1366, 768), (390, 844)];

	private IReadOnlyList<string> AdminRoutes() =>
	[
		"/", "/wall", "/hours", "/hours/closing", "/hours/import", "/absences", "/projects", $"/projects/{fixture.Ids.ProjectId}", "/team",
		"/reports", "/reports/hours", "/reports/costs", "/reports/profitability", "/reports/rag", $"/reports/rag/{fixture.Ids.ProjectId}",
		"/reports/service-report", "/people", $"/people/{fixture.Ids.PersonId}", "/clients", $"/clients/{fixture.Ids.ClientId}", "/feedback",
		$"/feedback/reviews/{fixture.Ids.ReviewId}", $"/feedback/people/{fixture.Ids.PersonId}", "/incidents", "/inventory",
		$"/inventory/assets/{fixture.Ids.AssetId}", "/inventory/my-equipment", "/profile", "/profile/notifications", "/change-password",
		"/settings", "/settings/company", "/settings/users", "/settings/boards", $"/settings/boards/{fixture.Ids.BoardConnectionId}/links",
		"/settings/boards/internal-tasks", "/settings/activity-types", "/settings/absence-types", "/settings/holidays", "/settings/mail",
		"/settings/rag", "/settings/exchange-rates", "/settings/audit", "/not-found",
	];

	private static readonly string[] CollaboratorRoutes =
	[
		"/", "/wall", "/hours", "/absences", "/projects", "/team", "/reports", "/feedback", "/incidents", "/inventory/my-equipment", "/profile",
		"/profile/notifications", "/change-password",
	];

	private static readonly string[] AnonymousRoutes = ["/login", "/forgot-password", "/reset-password?token=demo"];

	[Fact]
	public async Task Capture_every_route()
	{
		if (!fixture.Enabled)
			return;
		var filter = (Environment.GetEnvironmentVariable(UiAuditFixture.RoutesVariable) ?? string.Empty)
			.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		// "/projects" takes the route and everything under it; "/$" only the exact route (the home).
		bool Wanted(string route) => filter.Length == 0 || filter.Any(f => f.EndsWith('$')
			? string.Equals(route.Split('?')[0], f.TrimEnd('$'), StringComparison.OrdinalIgnoreCase)
			: route.Split('?')[0].StartsWith(f, StringComparison.OrdinalIgnoreCase));

		var widths = (Environment.GetEnvironmentVariable(UiAuditFixture.ViewportsVariable) ?? string.Empty)
			.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		foreach (var (width, height) in Viewports.Where(v => widths.Length == 0 || widths.Contains(v.Width.ToString(System.Globalization.CultureInfo.InvariantCulture))))
		{
			var folder = Path.Combine(fixture.OutputFolder, width.ToString(System.Globalization.CultureInfo.InvariantCulture));
			Directory.CreateDirectory(folder);

			var anonymous = await fixture.NewPageAsync(width, height);
			foreach (var route in AnonymousRoutes.Where(Wanted))
				await CaptureAsync(anonymous, route, Path.Combine(folder, $"anon-{Slug(route)}.jpg"), shell: false);
			await anonymous.Context.CloseAsync();

			var collaboratorRoutes = CollaboratorRoutes.Concat(await AbsenceWeekRoutesAsync()).ToList();
			foreach (var (role, user, routes) in new[] { ("admin", DemoData.AdminUser, AdminRoutes()), ("colab", DemoData.CollaboratorUser, (IReadOnlyList<string>)collaboratorRoutes) })
			{
				var page = await fixture.NewPageAsync(width, height);
				await page.GotoAsync("/login");
				await page.Locator("#user").FillAsync(user);
				await page.Locator("#password").FillAsync(DemoData.Password);
				await page.GetByTestId("login-login").ClickAsync();
				await Expect(page).ToHaveURLAsync(new Regex("/$"), new() { Timeout = 60_000 });
				foreach (var route in routes.Where(Wanted))
					await CaptureAsync(page, route, Path.Combine(folder, $"{role}-{Slug(route)}.jpg"), shell: true);
				await page.Context.CloseAsync();
			}
		}
	}

	/// <summary>"My hours" on the week of the collaborator's approved absence: the grid with the absences strip.</summary>
	private async Task<IReadOnlyList<string>> AbsenceWeekRoutesAsync()
	{
		var date = await fixture.Api.WithDbAsync(db => db.Set<AbsenceRequest>()
			.Where(a => a.Status == AbsenceStatus.Approved && db.Set<User>().Any(u => u.PersonId == a.PersonId && u.UserName == DemoData.CollaboratorUser))
			.OrderByDescending(a => a.StartDate).Select(a => (DateOnly?)a.StartDate).FirstOrDefaultAsync());
		return date is { } d ? [$"/hours?week={d:yyyy-MM-dd}"] : [];
	}

	private async Task CaptureAsync(IPage page, string route, string file, bool shell)
	{
		fixture.SyncClock();
		await page.GotoAsync(route);
		try
		{
			if (shell)
				await page.Locator(".q-topbar").WaitForAsync(new() { Timeout = 45_000 });
			else
				await page.Locator("main, .q-login, form").First.WaitForAsync(new() { Timeout = 45_000 });
		}
		catch (TimeoutException)
		{
			// The page did not get to the shell (an error, a long load): the screenshot shows what the user sees.
			Console.WriteLine($"{route}: the shell did not appear in 45 s");
		}
		try
		{
			await page.WaitForLoadStateAsync(LoadState.NetworkIdle, new() { Timeout = 4_000 });
		}
		catch (TimeoutException)
		{
			// The notifications hub keeps a connection open: the page is captured anyway.
		}
		try
		{
			await page.WaitForFunctionAsync("() => !document.querySelector('.q-loading, .mud-skeleton, .mud-table-loading, .mud-progress-circular')", null, new() { Timeout = 8_000 });
		}
		catch (TimeoutException)
		{
			// Something keeps spinning: that is a finding too.
		}
		// The fonts (Inter) are part of what is reviewed: never a screenshot with the fallback font.
		await page.EvaluateAsync("() => document.fonts.ready");
		await page.WaitForTimeoutAsync(400);
		await page.ScreenshotAsync(new() { Path = file, FullPage = true, Type = ScreenshotType.Jpeg, Quality = 70 });
	}

	private static string Slug(string route)
	{
		var path = route.Split('?')[0].Trim('/');
		if (route.Contains("?week=", StringComparison.Ordinal))
			path += "_absence-week";
		path = Regex.Replace(path, "[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}", "id");
		return path.Length == 0 ? "home" : path.Replace('/', '_');
	}
}
