using System.Net.Http.Headers;
using System.Net.Http.Json;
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
/// Development environment, which the SDK reads from <see cref="IHostEnvironment"/>: see <see cref="DevelopmentForBassline"/>). Program.cs reads the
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

	/// <summary>Starts the host (migrations and seed included).</summary>
	public async Task StartAsync()
	{
		await StartGate.WaitAsync();
		try
		{
			TestSettings.Apply(ConnectionString);
			foreach (var (name, value) in ExtraEnvironment ?? new Dictionary<string, string?>())
				Environment.SetEnvironmentVariable(name, value);
			try
			{
				StartServer();
			}
			finally
			{
				foreach (var name in (ExtraEnvironment ?? new Dictionary<string, string?>()).Keys)
					Environment.SetEnvironmentVariable(name, null);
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
			DevelopmentForBassline(services);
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
		Set("Quorum__DataDirectory", Path.Combine(AppContext.BaseDirectory, "test-data"));
		Set("Hours__Reminders__Enabled", "false");
		// The SDK device challenge limit (30 per minute and IP) counts with the API TimeProvider, which in the tests is a
		// controlled clock: the one-minute window never closes and, after 30 openings of the web from 127.0.0.1, every request would get 429.
		Set("BasslineDeviceProof__ChallengesPerMinutePerIp", "100000");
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
