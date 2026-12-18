using System.Diagnostics;
using Microsoft.Playwright;
using Quorum.Testing;

namespace Quorum.UiE2E.Infrastructure;

/// <summary>
/// Quorum.Api with its REAL server license (no development bypass) against a fake Bassline, serving the published web on Kestrel (localhost),
/// and Chromium. Unlike <see cref="UiFixture"/> (SDK development bypass), here the browser is a real delegated client of the SDK: it takes its
/// seat with the key on the license screen, signs the login and the refresh, and shows the license screen of the SDK when the server license
/// fails. The tests run serially and leave the server license valid when they finish.
/// </summary>
public sealed class LicenseUiFixture : IAsyncLifetime
{
	/// <summary>Interval of the server license watcher of the web (<c>BasslineAuth:ServerLicenseWatchSeconds</c>, 60 s by default) in the tests.</summary>
	public const int WatchSeconds = 3;

	private IPlaywright? _playwright;

	public QuorumApiFactory Api { get; private set; } = null!;
	public ServerLicenseEnvironment License { get; private set; } = null!;
	public IBrowser Browser { get; private set; } = null!;
	public string BaseUrl { get; private set; } = string.Empty;

	public async Task InitializeAsync()
	{
		var webRoot = await UiFixture.PublishWebAsync();
		License = await ServerLicenseEnvironment.CreateAsync();
		var connection = await PostgresServer.CreateDatabaseAsync("quorum_ui_license");
		Api = new QuorumApiFactory(connection)
		{
			License = License,
			ExtraEnvironment = new Dictionary<string, string?> { ["Quorum__WebRoot"] = webRoot },
		};
		Api.UseKestrel(0);
		await Api.StartAsync();
		BaseUrl = Api.ClientOptions.BaseAddress.ToString().TrimEnd('/').Replace("127.0.0.1", "localhost", StringComparison.Ordinal);
		await Api.ActivateServerAsync();
		await TestData.EnsureAdminPasswordChangedAsync(Api);

		Assertions.SetDefaultExpectTimeout(45_000);
		_playwright = await Playwright.CreateAsync();
		Browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = !Debugger.IsAttached });
		await WarmUpAsync();
	}

	/// <summary>The first cold load of the web takes much longer than the following ones: once here, up to the license screen.</summary>
	private async Task WarmUpAsync()
	{
		var page = await NewPageAsync();
		var console = new List<string>();
		page.Console += (_, m) => console.Add($"{m.Type}: {m.Text}");
		try
		{
			await page.GotoAsync("/login", new PageGotoOptions { Timeout = 180_000 });
			await page.Locator(LicenseUi.KeySegments).Or(LicenseUi.ActivateWithKeyButton(page)).First
				.WaitForAsync(new LocatorWaitForOptions { Timeout = 180_000 });
		}
		catch (TimeoutException)
		{
			throw new TimeoutException($"The web did not reach the license screen.{Environment.NewLine}{string.Join(Environment.NewLine, console)}{Environment.NewLine}{await page.ContentAsync()}");
		}
		finally
		{
			await page.Context.CloseAsync();
		}
	}

	/// <summary>
	/// New browser (own context: no seat, no session). <paramref name="watchSeconds"/> is the interval of the server license watcher of the
	/// SDK, given to the web through its wwwroot/appsettings.json (0 = off: only a request rejected by the API reveals the loss).
	/// </summary>
	public async Task<IPage> NewPageAsync(int watchSeconds = WatchSeconds)
	{
		var context = await Browser.NewContextAsync(new BrowserNewContextOptions { BaseURL = BaseUrl, Locale = "es-AR", ViewportSize = new() { Width = 1440, Height = 900 } });
		context.SetDefaultTimeout(45_000);
		await context.RouteAsync("**/appsettings.json", route => route.FulfillAsync(new RouteFulfillOptions
		{
			Status = 200,
			ContentType = "application/json",
			Body = $$"""{ "BasslineAuth": { "ServerLicenseWatchSeconds": {{watchSeconds}} } }""",
		}));
		return await context.NewPageAsync();
	}

	public async Task DisposeAsync()
	{
		if (Browser is not null)
			await Browser.DisposeAsync();
		_playwright?.Dispose();
		if (Api is not null)
		{
			await Api.DisposeAsync();
			await PostgresServer.DropDatabaseAsync(Api.ConnectionString);
		}
		if (License is not null)
			await License.DisposeAsync();
	}
}

[CollectionDefinition(Name)]
public sealed class LicenseUiCollection : ICollectionFixture<LicenseUiFixture>
{
	public const string Name = "ui-license";
}

/// <summary>Selectors and steps of the license screen of the SDK (Bassline.Components: BasslineLicensePage and BasslineLicenseStatusPanel).</summary>
public static class LicenseUi
{
	public const string KeySegments = "input.bl-cdkey__segment";
	public const string StatusPanel = ".bl-license-status";
	public const string LoginUser = "#user";

	public static ILocator Panel(IPage page) => page.Locator(StatusPanel);

	public static ILocator ActivateWithKeyButton(IPage page) => page.Locator(".bl-actions button", new() { HasText = "Activar con una licencia" });

	public static ILocator RetryButton(IPage page) => page.Locator(".bl-actions button", new() { HasText = "Reintentar" });

	public static ILocator ActivateButton(IPage page) => page.Locator("button.bl-btn.bl-btn--primary", new() { HasText = "Activar licencia" });

	/// <summary>Leaves the splash at once (a click skips it).</summary>
	public static async Task SkipSplashAsync(IPage page)
	{
		var splash = page.Locator(".bl-wait-skip");
		if (await splash.CountAsync() > 0 && await splash.First.IsVisibleAsync())
			await splash.First.ClickAsync(new() { Timeout = 2_000 }).ContinueWith(_ => { });
	}

	/// <summary>Types the key block by block (the component moves the focus when a block is complete) and activates it.</summary>
	public static async Task EnterKeyAsync(IPage page, string key = FakeBassline.ValidKey)
	{
		var segments = page.Locator(KeySegments);
		await segments.First.WaitForAsync(new() { Timeout = 60_000 });
		var blocks = key.Split('-');
		for (var i = 0; i < blocks.Length; i++)
		{
			var segment = segments.Nth(i);
			await segment.ClickAsync();
			await segment.PressSequentiallyAsync(blocks[i], new() { Delay = 30 });
			await Assertions.Expect(segment).ToHaveValueAsync(blocks[i]);
		}
		await ActivateButton(page).ClickAsync();
	}

	/// <summary>The "valid license" card is skipped with a click; then the route of the app.</summary>
	public static async Task SkipSuccessCardAsync(IPage page)
	{
		var card = page.Locator(".bl-license-card--skippable");
		if (await card.CountAsync() > 0)
			await card.First.ClickAsync(new() { Timeout = 2_000 }).ContinueWith(_ => { });
	}
}
