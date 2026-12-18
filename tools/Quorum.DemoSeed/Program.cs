using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using Quorum.Model.People;
using Quorum.Model.Projects;
using Quorum.Model.Security;
using Quorum.Model.TimeTracking;
using Quorum.Persistence;
using Quorum.Persistence.Context;
using Quorum.Services.Settings;

namespace Quorum.DemoSeed;

/// <summary>
/// Seeds <see cref="DemoData"/> in the database Quorum.Api uses in Development: same configuration (appsettings.json, appsettings.Development.json,
/// user-secrets quorum-api-dev and environment variables) or <c>--connection</c>. Applies the pending migrations and the factory data (the same
/// initializer of the API), looks at what is there and only then seeds. It never deletes anything.
/// </summary>
internal static class Program
{
	private const string UserSecretsId = "quorum-api-dev";

	private static async Task<int> Main(string[] args)
	{
		Console.OutputEncoding = System.Text.Encoding.UTF8;
		string? connection = null;
		var dryRun = false;
		DateOnly? today = null;
		var error = Console.Error;
		var pending = new Queue<string>(args);
		while (pending.TryDequeue(out var arg))
		{
			switch (arg)
			{
				case "--connection" when pending.Count > 0:
					connection = pending.Dequeue();
					break;
				case "--today" when pending.Count > 0 && DateOnly.TryParseExact(pending.Peek(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date):
					today = date;
					pending.Dequeue();
					break;
				case "--dry-run":
					dryRun = true;
					break;
				case "--reset-demo":
					await error.WriteLineAsync("--reset-demo no está disponible: lo sembrado no se puede separar con certeza de lo que se cargó después a mano");
					await error.WriteLineAsync("(horas, comentarios o asignaciones sobre las personas y proyectos de demo). La herramienta nunca borra datos.");
					return 2;
				case "-h" or "--help":
					PrintHelp();
					return 0;
				default:
					await error.WriteLineAsync($"Argumento desconocido o incompleto: {arg}");
					PrintHelp();
					return 2;
			}
		}

		var configuration = BuildConfiguration();
		var ownConnection = connection is not null;
		connection ??= configuration["Database:PostgreSQLConnectionString"] is { Length: > 0 } configured ? configured : configuration.GetConnectionString("DefaultConnection");
		if (string.IsNullOrWhiteSpace(connection))
		{
			await error.WriteLineAsync("Falta la cadena de conexión: configurá los user-secrets de Quorum.Api (id quorum-api-dev) o pasá --connection.");
			return 2;
		}
		var target = new NpgsqlConnectionStringBuilder(connection);
		Console.WriteLine($"Base: {target.Database} en {target.Host}:{target.Port.ToString(CultureInfo.InvariantCulture)} (usuario {target.Username})");

		var services = new ServiceCollection();
		services.AddLogging(l => l.AddSimpleConsole(o => o.SingleLine = true).SetMinimumLevel(LogLevel.Warning));
		services.AddQuorumPersistence(connection);
		services.Configure<SeedOptions>(configuration.GetSection(SeedOptions.SectionName));
		// Only on an empty database (without administrator). Never inside the repository: for the API's own database it is the same file the API
		// writes (the previous one belonged to an administrator that no longer exists); for another database (--connection) it is named after it.
		// The API keeps it in the server data folder of the Bassline SDK (BASSLINE_SERVER_DATA_DIR or %ProgramData%\Bassline\ServerData\Quorum-v1.0).
		var dataDirectory = Environment.GetEnvironmentVariable("BASSLINE_SERVER_DATA_DIR") is { Length: > 0 } configuredDirectory
			? Path.GetFullPath(configuredDirectory)
			: Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Bassline", "ServerData", "Quorum-v1.0");
		var adminPasswordFile = Path.Combine(dataDirectory, ownConnection ? $"initial-admin-{target.Database}.txt" : "initial-admin.txt");
		services.PostConfigure<SeedOptions>(o => o.AdminPasswordFile = adminPasswordFile);
		services.AddScoped<IDatabaseInitializer, DatabaseInitializer>();
		await using var provider = services.BuildServiceProvider();
		await using var scope = provider.CreateAsyncScope();
		var db = scope.ServiceProvider.GetRequiredService<QuorumDbContext>();

		var migrations = (await db.Database.GetPendingMigrationsAsync()).ToList();
		var applied = (await db.Database.GetAppliedMigrationsAsync()).ToList();
		Console.WriteLine(migrations.Count == 0 ? "Migraciones: al día." : $"Migraciones pendientes: {string.Join(", ", migrations)}");
		if (applied.Count > 0)
			await PrintContentsAsync(db, "Antes");
		if (dryRun)
		{
			Console.WriteLine("--dry-run: no se cambió nada.");
			return 0;
		}

		// The same initializer of the API: migrations and factory data (roles, activity and absence types, holidays, RAG factors, channels,
		// and the admin user only if there is no administrator). Idempotent.
		await scope.ServiceProvider.GetRequiredService<IDatabaseInitializer>().InitializeAsync();

		if (await DemoData.IsSeededAsync(db))
		{
			Console.WriteLine($"Ya hay datos de demo en esta base (usuario {DemoData.AdminUser} o marca {DemoData.MarkerKey}): no se carga nada.");
			Console.WriteLine($"Los usuarios de demo entran con la contraseña {DemoData.Password}.");
			return 0;
		}
		var manualPeople = await db.Set<Person>().CountAsync();
		var manualUsers = await db.Set<User>().CountAsync(u => u.UserName != "admin");
		if (manualPeople > 0 || manualUsers > 0)
			Console.WriteLine($"Hay datos cargados a mano ({manualPeople.ToString(CultureInfo.InvariantCulture)} personas, {manualUsers.ToString(CultureInfo.InvariantCulture)} usuarios además de admin): se agrega la demo sin tocarlos.");

		var day = today ?? DateOnly.FromDateTime(DateTime.Now);
		Console.WriteLine($"Sembrando la demo con fecha de hoy {day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}...");
		var ids = await DemoData.SeedAsync(db, day);

		await PrintContentsAsync(db, "Después");
		Console.WriteLine();
		Console.WriteLine($"Usuarios de demo (contraseña de todos: {DemoData.Password}):");
		foreach (var user in ids.Users)
			Console.WriteLine($"  {user.UserName,-20} {user.FullName,-20} {user.Role}");
		Console.WriteLine("El usuario admin no se tocó.");
		return 0;
	}

	private static void PrintHelp()
	{
		Console.WriteLine("Quorum.DemoSeed: carga datos de prueba en la base de desarrollo de Quorum.");
		Console.WriteLine("  dotnet run --project tools/Quorum.DemoSeed [-- opciones]");
		Console.WriteLine("  --connection <cadena>   otra base (por defecto la de Quorum.Api en Development)");
		Console.WriteLine("  --dry-run               solo muestra qué hay, no cambia nada");
		Console.WriteLine("  --today yyyy-MM-dd      fecha de referencia (por defecto hoy)");
	}

	private static async Task PrintContentsAsync(QuorumDbContext db, string title)
	{
		var hours = await db.Set<TimeEntry>().SumAsync(e => (decimal?)e.Hours) ?? 0;
		Console.WriteLine(
			$"{title}: {(await db.Set<Person>().CountAsync()).ToString(CultureInfo.InvariantCulture)} personas, " +
			$"{(await db.Set<User>().CountAsync()).ToString(CultureInfo.InvariantCulture)} usuarios, " +
			$"{(await db.Set<Project>().CountAsync()).ToString(CultureInfo.InvariantCulture)} proyectos, " +
			$"{(await db.Set<Timesheet>().CountAsync()).ToString(CultureInfo.InvariantCulture)} semanas de horas, " +
			$"{(await db.Set<TimeEntry>().CountAsync()).ToString(CultureInfo.InvariantCulture)} registros ({hours.ToString("0", CultureInfo.InvariantCulture)} h)");
	}

	/// <summary>The configuration of Quorum.Api in Development: its appsettings (if the repository is found), its user-secrets and the environment.</summary>
	private static IConfiguration BuildConfiguration()
	{
		var builder = new ConfigurationBuilder();
		if (FindApiDirectory() is { } api)
		{
			builder.AddJsonFile(Path.Combine(api, "appsettings.json"), optional: true);
			builder.AddJsonFile(Path.Combine(api, "appsettings.Development.json"), optional: true);
		}
		return builder.AddUserSecrets(UserSecretsId).AddEnvironmentVariables().Build();
	}

	private static string? FindApiDirectory()
	{
		foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
		{
			for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
			{
				var api = Path.Combine(dir.FullName, "src", "Quorum.Api");
				if (File.Exists(Path.Combine(api, "appsettings.json")))
					return api;
			}
		}
		return null;
	}
}
