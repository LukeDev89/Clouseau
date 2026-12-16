using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Quorum.Contracts.Seguridad;
using Quorum.Persistence.Context;
using Quorum.Services.Sistema;

namespace Quorum.Testing;

/// <summary>
/// Quorum.Api real (controladores, JWT, EF, migraciones y seed) sobre una base Postgres propia, sin salir a la red: correo y cotizaciones
/// con dobles, reloj controlado y licencia con el salto de pruebas (Debug + entorno Testing + QuorumLicense:DevBypass). Program.cs lee la
/// configuración al construir el host, por eso los valores van por variables de entorno (<see cref="TestSettings.Apply"/>).
/// </summary>
public sealed class QuorumApiFactory(string connectionString) : WebApplicationFactory<Program>
{
	private static readonly SemaphoreSlim StartGate = new(1, 1);

	public string ConnectionString { get; } = connectionString;
	public ManualTimeProvider Clock { get; } = new();
	public FakeMailTransport Mail { get; } = new();
	public FakeExchangeRateProvider ExchangeRates { get; } = new();

	/// <summary>Servicios extra de la prueba (por ejemplo, reemplazar un proveedor externo de un módulo).</summary>
	public Action<IServiceCollection>? ConfigureServices { get; init; }

	/// <summary>Variables de entorno solo para este arranque.</summary>
	public IReadOnlyDictionary<string, string?>? ExtraEnvironment { get; init; }

	/// <summary>Arranca el host (migraciones y seed incluidos).</summary>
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
			ConfigureServices?.Invoke(services);
		});
	}

	/// <summary>Contexto de EF sobre la base de la prueba (para armar datos con <see cref="TestData"/> o verificar).</summary>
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

	/// <summary>Cliente sin sesión.</summary>
	public HttpClient Anonymous() => CreateClient();

	/// <summary>Inicia sesión y devuelve un cliente con el JWT y la respuesta del login.</summary>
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
			throw new InvalidOperationException($"Login de {userName} falló: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
		var login = (await response.Content.ReadFromJsonAsync<LoginResponse>())!;
		client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
		return (client, login);
	}

	/// <summary>Sesión del administrador del seed con la contraseña ya cambiada (sin la restricción de cambio obligatorio).</summary>
	public async Task<HttpClient> AdminAsync()
	{
		await TestData.EnsureAdminPasswordChangedAsync(this);
		return (await LoginAsync(TestSettings.AdminUserName, TestSettings.AdminPasswordChanged)).Client;
	}
}

/// <summary>Configuración del proceso de pruebas para Quorum.Api.</summary>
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
		Set("QuorumLicense__DevBypass", "true");
		Set("QuorumLicense__DataDirectory", Path.Combine(AppContext.BaseDirectory, "test-data"));
		Set("BasslineServerLicense__BackgroundRefresh", "false");
		Set("RateLimiting__Enabled", "false");
		Set("Correo__WorkerEnabled", "false");
		Set("Boards__WorkerEnabled", "false");
		Set("ExchangeRate__Enabled", "false");
		Set("ExchangeRate__ProviderUrl", "http://127.0.0.1:9/");
		Set("BASSLINE_LOGS_DIR", Path.Combine(AppContext.BaseDirectory, "test-logs"));
	}

	private static void Set(string key, string value) => Environment.SetEnvironmentVariable(key, value);
}
