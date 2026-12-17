using System.Diagnostics;
using Microsoft.Playwright;
using Quorum.Testing;

namespace Quorum.UiE2E.Infrastructure;

/// <summary>
/// Publishes the web (once per run), starts the API with Kestrel serving it and opens Chromium. Each test uses its own browser
/// context (clean IndexedDB and storage).
/// </summary>
public sealed class UiFixture : IAsyncLifetime
{
	private IPlaywright? _playwright;

	public QuorumApiFactory Api { get; private set; } = null!;
	public IBrowser Browser { get; private set; } = null!;
	public string BaseUrl { get; private set; } = string.Empty;

	public async Task InitializeAsync()
	{
		var webRoot = await PublishWebAsync();
		var connection = await PostgresServer.CreateDatabaseAsync("quorum_ui");
		Api = new QuorumApiFactory(connection) { ExtraEnvironment = new Dictionary<string, string?> { ["Quorum__WebRoot"] = webRoot } };
		Api.UseKestrel(0);
		await Api.StartAsync();
		BaseUrl = Api.ClientOptions.BaseAddress.ToString().TrimEnd('/').Replace("127.0.0.1", "localhost", StringComparison.Ordinal);

		// The web startup includes the splash and the license card of the Bassline shell (a few seconds each).
		Assertions.SetDefaultExpectTimeout(45_000);
		_playwright = await Playwright.CreateAsync();
		Browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = !Debugger.IsAttached });
		await WarmUpAsync();
	}

	/// <summary>
	/// The first cold load (compression of the web files, API JIT) takes much longer than the following ones: it is done once here,
	/// with a long wait, so the first test does not depend on it.
	/// </summary>
	private async Task WarmUpAsync()
	{
		var page = await NewPageAsync();
		try
		{
			await page.GotoAsync("/login", new PageGotoOptions { Timeout = 180_000 });
			await page.Locator("#user").WaitForAsync(new LocatorWaitForOptions { Timeout = 180_000 });
		}
		finally
		{
			await page.Context.CloseAsync();
		}
	}

	/// <summary>
	/// The API clock is manual: if it stayed at the start of the run, after the lifetime of the JWT (long runs) the browser would see
	/// every new token as expired and end on the login page. Each new page catches it up with the real time (it never goes back).
	/// </summary>
	public void SyncClock()
	{
		if (Api.Clock.GetUtcNow() < DateTimeOffset.UtcNow)
			Api.Clock.Set(DateTimeOffset.UtcNow);
	}

	public async Task<IPage> NewPageAsync()
	{
		SyncClock();
		var context = await Browser.NewContextAsync(new BrowserNewContextOptions { BaseURL = BaseUrl, Locale = "es-AR", ViewportSize = new() { Width = 1440, Height = 900 } });
		context.SetDefaultTimeout(45_000);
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
	}

	private static readonly SemaphoreSlim PublishGate = new(1, 1);
	private static string? _published;

	/// <summary>dotnet publish of Quorum.Web in Release; returns the published wwwroot folder.</summary>
	internal static async Task<string> PublishWebAsync()
	{
		await PublishGate.WaitAsync();
		try
		{
			if (_published is not null)
				return _published;
			var repo = FindRepoRoot();
			// Folder of this repository (hash of the path): two clones or worktrees running at the same time do not overwrite each other's publish output.
			var output = Path.Combine(Path.GetTempPath(), "quorum-ui-e2e", RepoKey(repo), "web");
			if (Directory.Exists(output))
				Directory.Delete(output, recursive: true);
			var psi = new ProcessStartInfo("dotnet", ["publish", Path.Combine(repo, "src", "Quorum.Web", "Quorum.Web.csproj"), "-c", Environment.GetEnvironmentVariable("QUORUM_E2E_CONFIGURATION") ?? "Release", "-o", output, "--nologo"])
			{
				RedirectStandardOutput = true,
				RedirectStandardError = true,
				UseShellExecute = false,
			};
			using var process = Process.Start(psi)!;
			var stdout = process.StandardOutput.ReadToEndAsync();
			var stderr = process.StandardError.ReadToEndAsync();
			await process.WaitForExitAsync();
			if (process.ExitCode != 0)
				throw new InvalidOperationException($"dotnet publish of Quorum.Web failed:\n{await stdout}\n{await stderr}");
			_published = Path.Combine(output, "wwwroot");
			return _published;
		}
		finally
		{
			PublishGate.Release();
		}
	}

	private static string RepoKey(string repo) =>
		Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Path.GetFullPath(repo).ToLowerInvariant())))[..12];

	internal static string FindRepoRoot()
	{
		var dir = new DirectoryInfo(AppContext.BaseDirectory);
		while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Quorum.slnx")))
			dir = dir.Parent;
		return dir?.FullName ?? throw new InvalidOperationException("Quorum.slnx was not found walking up from the test folder.");
	}
}

[CollectionDefinition(Name)]
public sealed class UiCollection : ICollectionFixture<UiFixture>
{
	public const string Name = "ui";
}
