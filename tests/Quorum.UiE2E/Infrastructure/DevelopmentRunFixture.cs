using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Microsoft.Playwright;
using Quorum.Testing;

namespace Quorum.UiE2E.Infrastructure;

/// <summary>
/// Quorum.Api run the way Visual Studio runs it: <c>dotnet run</c> in Debug with <c>ASPNETCORE_ENVIRONMENT=Development</c>, the web served
/// from the Debug build of Quorum.Web (static web assets, not a publication) and the development license bypass of the SDK. Only the
/// database (an isolated one in the test PostgreSQL), the port and the data folder are overridden.
/// </summary>
public sealed class DevelopmentRunFixture : IAsyncLifetime
{
	public const string AdminUserName = "admin";
	public const string AdminPassword = "Admin2026dev!";

	private Process? _api;
	private IPlaywright? _playwright;
	private string _connectionString = string.Empty;
	private string _dataDirectory = string.Empty;
	private readonly List<string> _output = [];

	public IBrowser Browser { get; private set; } = null!;
	public string BaseUrl { get; private set; } = string.Empty;

	public async Task InitializeAsync()
	{
		_connectionString = await PostgresServer.CreateDatabaseAsync("quorum_dev_run");
		_dataDirectory = Path.Combine(Path.GetTempPath(), "quorum-dev-run", Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(_dataDirectory);
		var port = FreePort();
		BaseUrl = $"http://localhost:{port}";

		var repo = FindRepoRoot();
		var psi = new ProcessStartInfo("dotnet", ["run", "--project", Path.Combine(repo, "src", "Quorum.Api", "Quorum.Api.csproj"), "-c", "Debug", "--no-launch-profile"])
		{
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			UseShellExecute = false,
			WorkingDirectory = Path.Combine(repo, "src", "Quorum.Api"),
		};
		psi.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
		psi.Environment["ASPNETCORE_URLS"] = BaseUrl;
		psi.Environment["Urls"] = BaseUrl;
		psi.Environment["ConnectionStrings__DefaultConnection"] = _connectionString;
		psi.Environment["BASSLINE_SERVER_DATA_DIR"] = _dataDirectory;
		psi.Environment["Seed__AdminUserName"] = AdminUserName;
		psi.Environment["Seed__AdminPassword"] = AdminPassword;
		psi.Environment["ExchangeRate__Enabled"] = "false";
		psi.Environment["Boards__WorkerEnabled"] = "false";
		psi.Environment["Mail__WorkerEnabled"] = "false";
		psi.Environment["Hours__Reminders__Enabled"] = "false";
		_api = Process.Start(psi)!;
		_api.OutputDataReceived += (_, e) => Collect(e.Data);
		_api.ErrorDataReceived += (_, e) => Collect(e.Data);
		_api.BeginOutputReadLine();
		_api.BeginErrorReadLine();
		await WaitForHealthAsync(TimeSpan.FromMinutes(6));

		_playwright = await Playwright.CreateAsync();
		Browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = !Debugger.IsAttached });
	}

	public async Task<IPage> NewPageAsync()
	{
		var context = await Browser.NewContextAsync(new BrowserNewContextOptions { BaseURL = BaseUrl, Locale = "es-AR", ViewportSize = new() { Width = 1440, Height = 900 } });
		context.SetDefaultTimeout(60_000);
		return await context.NewPageAsync();
	}

	/// <summary>Every line of the API console so far.</summary>
	public IReadOnlyList<string> ApiLines()
	{
		lock (_output)
			return [.. _output];
	}

	/// <summary>The last lines of the API console (for the failure message).</summary>
	public string ApiOutput()
	{
		lock (_output)
			return string.Join(Environment.NewLine, _output.TakeLast(60));
	}

	public async Task DisposeAsync()
	{
		if (Browser is not null)
			await Browser.DisposeAsync();
		_playwright?.Dispose();
		if (_api is { HasExited: false })
		{
			_api.Kill(entireProcessTree: true);
			await _api.WaitForExitAsync();
		}
		_api?.Dispose();
		await PostgresServer.DropDatabaseAsync(_connectionString);
		try
		{
			Directory.Delete(_dataDirectory, recursive: true);
		}
		catch (IOException)
		{
			// The DataProtection keys may still be open for a moment: the temp folder is cleaned up later.
		}
	}

	private void Collect(string? line)
	{
		if (line is null)
			return;
		lock (_output)
			_output.Add(line);
	}

	private async Task WaitForHealthAsync(TimeSpan timeout)
	{
		using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
		var until = DateTime.UtcNow + timeout;
		while (DateTime.UtcNow < until)
		{
			if (_api!.HasExited)
				throw new InvalidOperationException($"Quorum.Api exited with code {_api.ExitCode}:{Environment.NewLine}{ApiOutput()}");
			try
			{
				if ((await http.GetAsync($"{BaseUrl}/health")).StatusCode == HttpStatusCode.OK)
					return;
			}
			catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
			{
				// Still building or starting.
			}
			await Task.Delay(1000);
		}
		throw new TimeoutException($"Quorum.Api did not answer /health in {timeout}:{Environment.NewLine}{ApiOutput()}");
	}

	private static int FreePort()
	{
		using var listener = new TcpListener(IPAddress.Loopback, 0);
		listener.Start();
		return ((IPEndPoint)listener.LocalEndpoint).Port;
	}

	private static string FindRepoRoot()
	{
		var dir = new DirectoryInfo(AppContext.BaseDirectory);
		while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Quorum.slnx")))
			dir = dir.Parent;
		return dir?.FullName ?? throw new InvalidOperationException("Quorum.slnx was not found above the test folder.");
	}
}

[CollectionDefinition(Name)]
public sealed class DevelopmentRunCollection : ICollectionFixture<DevelopmentRunFixture>
{
	public const string Name = "development-run";
}
