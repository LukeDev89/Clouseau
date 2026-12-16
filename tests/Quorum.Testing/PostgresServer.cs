using Npgsql;
using Testcontainers.PostgreSql;

namespace Quorum.Testing;

/// <summary>
/// Un PostgreSQL por proceso de pruebas (Testcontainers, puerto dinámico) del que se crean bases aisladas por fixture. Con la variable
/// <c>QUORUM_TEST_POSTGRES</c> (cadena de conexión a un servidor ya levantado) no se usa Docker.
/// </summary>
public static class PostgresServer
{
	public const string ExternalVariable = "QUORUM_TEST_POSTGRES";

	private static readonly SemaphoreSlim Gate = new(1, 1);
	private static PostgreSqlContainer? _container;
	private static string? _adminConnectionString;

	/// <summary>Crea una base nueva y vacía y devuelve su cadena de conexión.</summary>
	public static async Task<string> CreateDatabaseAsync(string prefix)
	{
		var admin = await AdminConnectionStringAsync();
		var clean = Sanitize(prefix);
		var name = $"{clean}_{Guid.NewGuid():N}"[..Math.Min(60, clean.Length + 33)];
		await using (var connection = new NpgsqlConnection(admin))
		{
			await connection.OpenAsync();
			await using var command = new NpgsqlCommand($"CREATE DATABASE \"{name}\"", connection);
			await command.ExecuteNonQueryAsync();
		}
		return new NpgsqlConnectionStringBuilder(admin) { Database = name, Pooling = true }.ConnectionString;
	}

	/// <summary>Borra una base creada con <see cref="CreateDatabaseAsync"/>.</summary>
	public static async Task DropDatabaseAsync(string connectionString)
	{
		var name = new NpgsqlConnectionStringBuilder(connectionString).Database;
		if (string.IsNullOrWhiteSpace(name) || _adminConnectionString is null)
			return;
		NpgsqlConnection.ClearAllPools();
		await using var connection = new NpgsqlConnection(_adminConnectionString);
		await connection.OpenAsync();
		await using var command = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{name}\" WITH (FORCE)", connection);
		await command.ExecuteNonQueryAsync();
	}

	private static async Task<string> AdminConnectionStringAsync()
	{
		if (_adminConnectionString is not null)
			return _adminConnectionString;
		await Gate.WaitAsync();
		try
		{
			if (_adminConnectionString is not null)
				return _adminConnectionString;
			var external = Environment.GetEnvironmentVariable(ExternalVariable);
			if (!string.IsNullOrWhiteSpace(external))
			{
				_adminConnectionString = new NpgsqlConnectionStringBuilder(external) { Database = "postgres" }.ConnectionString;
				return _adminConnectionString;
			}
			_container = new PostgreSqlBuilder("postgres:17-alpine").WithLabel("quorum-tests", "true").Build();
			await _container.StartAsync();
			AppDomain.CurrentDomain.ProcessExit += (_, _) =>
			{
				try
				{
					_container.DisposeAsync().AsTask().GetAwaiter().GetResult();
				}
				catch (Exception)
				{
					// Ryuk lo elimina igual al cerrarse el proceso.
				}
			};
			_adminConnectionString = new NpgsqlConnectionStringBuilder(_container.GetConnectionString()) { Database = "postgres" }.ConnectionString;
			return _adminConnectionString;
		}
		finally
		{
			Gate.Release();
		}
	}

	private static string Sanitize(string prefix) =>
		new string(prefix.ToLowerInvariant().Where(c => char.IsAsciiLetterOrDigit(c) || c == '_').ToArray()) is { Length: > 0 } s ? s : "quorum";
}
