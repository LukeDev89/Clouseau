using Microsoft.Playwright;
using Quorum.DemoSeed;
using Quorum.Testing;

namespace Quorum.UiE2E.Infrastructure;

/// <summary>
/// Visual audit: its own API and database with <see cref="DemoData"/> (a realistic company). It only starts when the environment variable
/// <see cref="OutputVariable"/> names the folder for the screenshots; otherwise it does nothing and <see cref="Enabled"/> is false, so
/// the normal run of UiE2E does not pay for it.
/// </summary>
public sealed class UiAuditFixture : IAsyncLifetime
{
	/// <summary>Folder for the screenshots (for example docs/ui-audit/despues). Relative paths start at the repository root.</summary>
	public const string OutputVariable = "QUORUM_UI_CAPTURE";

	/// <summary>Optional: comma separated route prefixes to capture (for example "/projects,/clients"; "/$" = only the home). Empty = all.</summary>
	public const string RoutesVariable = "QUORUM_UI_CAPTURE_ROUTES";

	/// <summary>Optional: comma separated widths to capture (1920, 1366, 390). Empty = the three.</summary>
	public const string ViewportsVariable = "QUORUM_UI_CAPTURE_VIEWPORTS";

	private IPlaywright? _playwright;

	public bool Enabled { get; private set; }
	public string OutputFolder { get; private set; } = string.Empty;
	public QuorumApiFactory Api { get; private set; } = null!;
	public IBrowser Browser { get; private set; } = null!;
	public string BaseUrl { get; private set; } = string.Empty;
	public DemoData.Ids Ids { get; private set; } = null!;

	public async Task InitializeAsync()
	{
		var output = Environment.GetEnvironmentVariable(OutputVariable);
		if (string.IsNullOrWhiteSpace(output))
			return;
		Enabled = true;
		var webRoot = await UiFixture.PublishWebAsync();
		OutputFolder = Path.IsPathRooted(output) ? output : Path.Combine(UiFixture.FindRepoRoot(), output);
		var connection = await PostgresServer.CreateDatabaseAsync("quorum_ui_audit");
		Api = new QuorumApiFactory(connection) { ExtraEnvironment = new Dictionary<string, string?> { ["Quorum__WebRoot"] = webRoot } };
		Api.UseKestrel(0);
		await Api.StartAsync();
		BaseUrl = Api.ClientOptions.BaseAddress.ToString().TrimEnd('/').Replace("127.0.0.1", "localhost", StringComparison.Ordinal);
		var today = DateOnly.FromDateTime(Api.Clock.GetUtcNow().UtcDateTime);
		Ids = await Api.WithDbAsync(db => DemoData.SeedAsync(db, today));

		_playwright = await Playwright.CreateAsync();
		Browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });
	}

	/// <summary>
	/// The API clock is manual (frozen at the start) but the browser session expires by the real time: a full run (about an hour) would
	/// end on the login page. Before each login and each route the clock catches up with the real time.
	/// </summary>
	public void SyncClock()
	{
		if (Api.Clock.GetUtcNow() < DateTimeOffset.UtcNow)
			Api.Clock.Set(DateTimeOffset.UtcNow);
	}

	public async Task<IPage> NewPageAsync(int width, int height)
	{
		SyncClock();
		var context = await Browser.NewContextAsync(new BrowserNewContextOptions
		{
			BaseURL = BaseUrl,
			Locale = "es-AR",
			ViewportSize = new() { Width = width, Height = height },
			ReducedMotion = ReducedMotion.Reduce,
			IsMobile = width < 600,
			HasTouch = width < 600,
		});
		context.SetDefaultTimeout(60_000);
		return await context.NewPageAsync();
	}

	public async Task DisposeAsync()
	{
		if (!Enabled)
			return;
		if (Browser is not null)
			await Browser.DisposeAsync();
		_playwright?.Dispose();
		if (Api is not null)
		{
			await Api.DisposeAsync();
			await PostgresServer.DropDatabaseAsync(Api.ConnectionString);
		}
	}
}

[CollectionDefinition(Name)]
public sealed class UiAuditCollection : ICollectionFixture<UiAuditFixture>
{
	public const string Name = "ui-audit";
}
