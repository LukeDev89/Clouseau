using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net;
using Bassline.AspNetCore.Licensing;
using Bassline.AuthSDK.Licensing;
using Bassline.AuthSDK.Models;
using Bassline.OfflineLicense;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Quorum.Contracts.Security;
using Quorum.Persistence.Context;
using Quorum.Services.Settings;

namespace Quorum.Testing;

/// <summary>
/// The real Quorum.Api (controllers, JWT, EF, migrations and seed) over its own Postgres database, without going out to the network: mail and
/// exchange rates with test doubles, a controlled clock and the license with the Bassline SDK development bypass (API in Debug + <c>AllowDevelopmentBypass</c> +
/// Development environment, which the SDK reads from <see cref="IHostEnvironment"/>: see <see cref="DevelopmentForBassline"/>) or, with
/// <see cref="License"/>, the real server license against a fake Bassline. Program.cs reads the
/// configuration when building the host, so the values go through environment variables (<see cref="TestSettings.Apply"/>).
/// </summary>
public sealed class QuorumApiFactory(string connectionString) : WebApplicationFactory<Program>
{
	private static readonly SemaphoreSlim StartGate = new(1, 1);

	public string ConnectionString { get; } = connectionString;
	public ManualTimeProvider Clock { get; } = new();
	public FakeMailTransport Mail { get; } = new();
	public FakeExchangeRateProvider ExchangeRates { get; } = new();

	/// <summary>Extra services for the test (for example, replacing an external provider of a module).</summary>
	public Action<IServiceCollection>? ConfigureServices { get; init; }

	/// <summary>Environment variables only for this startup.</summary>
	public IReadOnlyDictionary<string, string?>? ExtraEnvironment { get; init; }

	/// <summary>
	/// Real server license against a fake Bassline (without the development bypass). Null = the SDK development bypass, as in most tests.
	/// </summary>
	public ServerLicenseEnvironment? License { get; init; }

	/// <summary>Header with which a test simulates a request from another computer of the network (without it, requests come from loopback).</summary>
	public const string RemoteIpHeader = "X-Test-Remote-Ip";

	private IEnumerable<KeyValuePair<string, string?>> StartupEnvironment =>
		(License?.Settings ?? new Dictionary<string, string?>()).Concat(ExtraEnvironment ?? new Dictionary<string, string?>());

	/// <summary>Starts the host (migrations and seed included).</summary>
	public async Task StartAsync()
	{
		await StartGate.WaitAsync();
		try
		{
			TestSettings.Apply(ConnectionString);
			// The variables of this startup are put back as they were afterwards: a host built later outside this gate (for example
			// WithWebHostBuilder in a test) must see the common TestSettings, not the real license settings of another API.
			var previous = StartupEnvironment.Select(v => v.Key).Distinct().ToDictionary(k => k, Environment.GetEnvironmentVariable);
			foreach (var (name, value) in StartupEnvironment)
				Environment.SetEnvironmentVariable(name, value);
			try
			{
				StartServer();
			}
			finally
			{
				foreach (var (name, value) in previous)
					Environment.SetEnvironmentVariable(name, value);
			}
		}
		finally
		{
			StartGate.Release();
		}
	}

	/// <summary>
	/// Another host over the same database and doubles with extra configuration (<see cref="WebApplicationFactory{TEntryPoint}.WithWebHostBuilder"/>),
	/// started here under the startup gate. Program.cs reads the connection string and the settings from process-wide environment variables
	/// when the host is built: built later, lazily, it could read those of another API starting at the same time in another collection.
	/// </summary>
	public WebApplicationFactory<Program> StartDerived(Action<IWebHostBuilder> configure)
	{
		StartGate.Wait();
		try
		{
			TestSettings.Apply(ConnectionString);
			var previous = StartupEnvironment.Select(v => v.Key).Distinct().ToDictionary(k => k, Environment.GetEnvironmentVariable);
			foreach (var (name, value) in StartupEnvironment)
				Environment.SetEnvironmentVariable(name, value);
			try
			{
				var derived = WithWebHostBuilder(configure);
				_ = derived.Server;
				return derived;
			}
			finally
			{
				foreach (var (name, value) in previous)
					Environment.SetEnvironmentVariable(name, value);
			}
		}
		finally
		{
			StartGate.Release();
		}
	}

	protected override void ConfigureWebHost(IWebHostBuilder builder)
	{
		builder.UseEnvironment("Testing");
		builder.ConfigureTestServices(services =>
		{
			services.RemoveAll<TimeProvider>();
			services.AddSingleton<TimeProvider>(Clock);
			services.RemoveAll<IQuorumMailTransport>();
			services.AddSingleton<IQuorumMailTransport>(Mail);
			services.RemoveAll<IExchangeRateProvider>();
			services.AddSingleton<IExchangeRateProvider>(ExchangeRates);
			if (License is null)
				DevelopmentForBassline(services);
			else
				RealLicense(services, License);
			ConfigureServices?.Invoke(services);
		});
	}

	/// <summary>
	/// The host runs in the Testing environment (it does not read appsettings.Development.json or the user-secrets, which point to the development
	/// database), but the SDK license bypass requires Development: the SDK sees a Development <see cref="IHostEnvironment"/>; the rest of the host stays in Testing.
	/// </summary>
	private static void DevelopmentForBassline(IServiceCollection services)
	{
		var descriptor = services.Last(d => d.ServiceType == typeof(IHostEnvironment));
		var testing = (IHostEnvironment)descriptor.ImplementationInstance!;
		services.Remove(descriptor);
		services.AddSingleton<IHostEnvironment>(new HostingEnvironment
		{
			EnvironmentName = Environments.Development,
			ApplicationName = testing.ApplicationName,
			ContentRootPath = testing.ContentRootPath,
			ContentRootFileProvider = testing.ContentRootFileProvider,
		});
	}

	/// <summary>
	/// Real server license: the host stays in Testing (no bypass), the seats of the browsers live in the fake Bassline and the SDK trusts the
	/// test issuer of the login lease (<c>DevelopmentIssuerKeys</c>, honoured by the SDK only because Quorum.Api is built in Debug and the
	/// environment is not Production). TestServer does not report the remote address: requests come from loopback (the server itself) unless
	/// they carry <see cref="RemoteIpHeader"/>.
	/// </summary>
	private static void RealLicense(IServiceCollection services, ServerLicenseEnvironment license)
	{
		var registered = services.LastOrDefault(d => d.ServiceType == typeof(BasslineAuthConfig) && d.ImplementationFactory is not null)
			?? throw new InvalidOperationException("Quorum.Api did not register the Bassline SDK configuration (AddBasslineServerLicense).");
		services.Remove(registered);
		services.AddSingleton(sp =>
		{
			var config = (BasslineAuthConfig)registered.ImplementationFactory!(sp);
			config.DevelopmentIssuerKeys.Add(FakeBassline.TestIssuerKey);
			return config;
		});
		services.RemoveAll<IDelegatedSeatClient>();
		services.AddSingleton<IDelegatedSeatClient>(license.Bassline.Seats);
		TrustTestOfflineIssuer(services);
		services.AddSingleton<IStartupFilter>(new RemoteIpStartupFilter());
	}

	/// <summary>
	/// Server <c>.blic</c> of the tests (§18.7): the SDK only trusts the embedded keys, so the test host replaces the offline license service with
	/// the same one of the SDK and a verifier that also trusts <see cref="ServerLicenseEnvironment.OfflineIssuerKey"/>. Everything else (topology,
	/// machine fingerprint, clock guard, revocation) is the SDK code. The API does not know that key.
	/// </summary>
	private static void TrustTestOfflineIssuer(IServiceCollection services)
	{
		services.RemoveAll<IOfflineLicenseService>();
		services.AddSingleton<IOfflineLicenseService>(sp =>
		{
			var config = sp.GetRequiredService<BasslineAuthConfig>();
			var factory = sp.GetRequiredService<IHttpClientFactory>();
			var verifier = new OfflineLicenseVerifier(OfflineLicenseTrustedKeys.Embedded.Append(ServerLicenseEnvironment.OfflineIssuerKey));
			return new OfflineLicenseService(config, null, () => factory.CreateClient("BasslineOfflineLicense"),
				sp.GetService<Microsoft.Extensions.Logging.ILogger<OfflineLicenseService>>(), verifier, null, sp.GetRequiredService<IOfflineLicenseGuard>());
		});
	}

	/// <summary>One turn of the server license cycle (refresh or full validation), as the background worker does.</summary>
	public Task RunLicenseCycleAsync(bool full = true) => Services.GetRequiredService<BasslineServerLicenseWorker>().RunCycleAsync(full);

	/// <summary>State of the server license (SDK).</summary>
	public ServerLicenseState LicenseState => Services.GetRequiredService<ServerLicenseState>();

	/// <summary>EF context over the test database (to build data with <see cref="TestData"/> or to verify).</summary>
	public async Task<T> WithDbAsync<T>(Func<QuorumDbContext, Task<T>> action)
	{
		await using var scope = Services.CreateAsyncScope();
		return await action(scope.ServiceProvider.GetRequiredService<QuorumDbContext>());
	}

	public async Task WithDbAsync(Func<QuorumDbContext, Task> action)
	{
		await using var scope = Services.CreateAsyncScope();
		await action(scope.ServiceProvider.GetRequiredService<QuorumDbContext>());
	}

	/// <summary>Client without a session.</summary>
	public HttpClient Anonymous() => CreateClient();

	/// <summary>Signs in and returns a client with the JWT and the login response.</summary>
	public async Task<(HttpClient Client, LoginResponse Login)> LoginAsync(string userName, string password, bool rememberMe = false)
	{
		var client = CreateClient();
		var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest
		{
			UserName = userName,
			Password = password,
			RememberMe = rememberMe,
			MachineId = TestSettings.MachineId,
		});
		if (!response.IsSuccessStatusCode)
			throw new InvalidOperationException($"Login of {userName} failed:{(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
		var login = (await response.Content.ReadFromJsonAsync<LoginResponse>())!;
		client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
		return (client, login);
	}

	/// <summary>Session of the seed administrator with the password already changed (without the required-change restriction).</summary>
	public async Task<HttpClient> AdminAsync()
	{
		await TestData.EnsureAdminPasswordChangedAsync(this);
		return (await LoginAsync(TestSettings.AdminUserName, TestSettings.AdminPasswordChanged)).Client;
	}
}

/// <summary>Test process configuration for Quorum.Api.</summary>
public static class TestSettings
{
	public const string JwtSecret = "quorum-tests-jwt-secret-0123456789-abcdefghijklmnopqrstuv";
	public const string AdminUserName = "admin";
	public const string AdminPassword = "Admin2026quorum";
	public const string AdminPasswordChanged = "Admin2026cambiada";
	public const string MachineId = "test-machine-0001";

	public static void Apply(string connectionString)
	{
		Set("ConnectionStrings__DefaultConnection", connectionString);
		Set("Jwt__SecretKey", JwtSecret);
		Set("Seed__AdminUserName", AdminUserName);
		Set("Seed__AdminEmail", "admin@quorum.test");
		Set("Seed__AdminPassword", AdminPassword);
		Set("BasslineServerLicense__AllowDevelopmentBypass", "true");
		Set("BasslineServerLicense__LicenseFilePath", Path.Combine(AppContext.BaseDirectory, "test-data", "server.lic"));
		// Server data folder of the SDK (jwt-secret.key, DataProtection keys, initial admin password), never %ProgramData% of this machine.
		Set("BASSLINE_SERVER_DATA_DIR", Path.Combine(AppContext.BaseDirectory, "test-data"));
		Set("Hours__Reminders__Enabled", "false");
		Set("BasslineServerLicense__BackgroundRefresh", "false");
		Set("RateLimiting__Enabled", "false");
		Set("Mail__WorkerEnabled", "false");
		Set("Boards__WorkerEnabled", "false");
		Set("ExchangeRate__Enabled", "false");
		Set("ExchangeRate__ProviderUrl", "http://127.0.0.1:9/");
		Set("BASSLINE_LOGS_DIR", Path.Combine(AppContext.BaseDirectory, "test-logs"));
	}

	private static void Set(string key, string value) => Environment.SetEnvironmentVariable(key, value);
}

/// <summary>Loopback as the remote address of TestServer requests, unless <see cref="QuorumApiFactory.RemoteIpHeader"/> says otherwise.</summary>
internal sealed class RemoteIpStartupFilter : IStartupFilter
{
	public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
	{
		app.Use(async (context, nextMiddleware) =>
		{
			if (context.Request.Headers.TryGetValue(QuorumApiFactory.RemoteIpHeader, out var value) && IPAddress.TryParse(value.ToString(), out var ip))
				context.Connection.RemoteIpAddress = ip;
			else
				context.Connection.RemoteIpAddress ??= IPAddress.Loopback;
			await nextMiddleware();
		});
		next(app);
	};
}
