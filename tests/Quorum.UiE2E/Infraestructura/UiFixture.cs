using System.Diagnostics;
using Microsoft.Playwright;
using Quorum.Testing;

namespace Quorum.UiE2E.Infraestructura;

/// <summary>
/// Publica la web (una vez por corrida), levanta la API con Kestrel sirviéndola y abre Chromium. Cada prueba usa su propio contexto
/// de navegador (IndexedDB y almacenamiento limpios).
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

		// El arranque de la web incluye el splash y la tarjeta de licencia del shell de Bassline (unos segundos cada uno).
		Assertions.SetDefaultExpectTimeout(45_000);
		_playwright = await Playwright.CreateAsync();
		Browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = !Debugger.IsAttached });
		await WarmUpAsync();
	}

	/// <summary>
	/// La primera carga en frío (compresión de los archivos de la web, JIT de la API) tarda bastante más que las siguientes: se hace una vez acá,
	/// con espera larga, para que la primera prueba no dependa de eso.
	/// </summary>
	private async Task WarmUpAsync()
	{
		var page = await NewPageAsync();
		try
		{
			await page.GotoAsync("/login", new PageGotoOptions { Timeout = 180_000 });
			await page.Locator("#usuario").WaitForAsync(new LocatorWaitForOptions { Timeout = 180_000 });
		}
		finally
		{
			await page.Context.CloseAsync();
		}
	}

	public async Task<IPage> NewPageAsync()
	{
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

	/// <summary>dotnet publish de Quorum.Web en Release; devuelve la carpeta wwwroot publicada.</summary>
	private static async Task<string> PublishWebAsync()
	{
		await PublishGate.WaitAsync();
		try
		{
			if (_published is not null)
				return _published;
			var repo = FindRepoRoot();
			// Carpeta propia de este repositorio (hash de la ruta): dos clones o worktrees corriendo a la vez no se pisan la publicación.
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
				throw new InvalidOperationException($"dotnet publish de Quorum.Web falló:\n{await stdout}\n{await stderr}");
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

	private static string FindRepoRoot()
	{
		var dir = new DirectoryInfo(AppContext.BaseDirectory);
		while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Quorum.slnx")))
			dir = dir.Parent;
		return dir?.FullName ?? throw new InvalidOperationException("No se encontró Quorum.slnx subiendo desde la carpeta de la prueba.");
	}
}

[CollectionDefinition(Name)]
public sealed class UiCollection : ICollectionFixture<UiFixture>
{
	public const string Name = "ui";
}
