using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;

namespace Quorum.Api.Infrastructure;

/// <summary>
/// Configuración que una instalación nueva del servidor tiene que tener sin que nadie edite archivos a mano (S-4, S-5):
/// la clave de firma de los JWT se genera sola la primera vez y la cadena de conexión es obligatoria (sin valores de ejemplo).
/// </summary>
public static class StartupConfiguration
{
	/// <summary>Bytes aleatorios de la clave de firma generada (512 bits; HS256 pide al menos 256).</summary>
	public const int GeneratedSecretBytes = 64;

	/// <summary>Largo mínimo aceptado para una clave configurada a mano (mismo criterio que Bassline.Security).</summary>
	public const int MinConfiguredSecretLength = 32;

	private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("Quorum.Api|Jwt:SecretKey|v1");

	/// <summary>
	/// Clave de firma de los JWT. Si <c>Jwt:SecretKey</c> está configurada se usa esa (al menos 32 caracteres). Si no, se lee la
	/// generada en la primera ejecución (<see cref="ResolveSecretFile"/>) o se genera una nueva de <see cref="GeneratedSecretBytes"/> bytes
	/// aleatorios y se guarda protegida: en Windows con DPAPI de máquina (solo la descifra una cuenta de ese equipo), en otros
	/// sistemas con permisos 600. Cambiarla (borrar el archivo) cierra todas las sesiones.
	/// </summary>
	public static string EnsureJwtSecret(IConfiguration configuration, ILogger? logger = null)
	{
		var configured = configuration["Jwt:SecretKey"];
		if (!string.IsNullOrWhiteSpace(configured))
		{
			if (configured.Length < MinConfiguredSecretLength)
				throw new InvalidOperationException(
					$"Jwt:SecretKey es demasiado corta ({configured.Length} caracteres; se exigen al menos {MinConfiguredSecretLength}). " +
					"Dejala vacía para que Quorum.Api genere y guarde una clave segura, o cargá una clave aleatoria larga.");
			return configured;
		}

		var path = ResolveSecretFile(configuration);
		if (File.Exists(path))
		{
			var stored = Unprotect(File.ReadAllBytes(path));
			if (stored.Length >= MinConfiguredSecretLength)
				return stored;
			throw new InvalidOperationException($"La clave de firma guardada en {path} está dañada. Borrá el archivo y reiniciá Quorum.Api para generar otra (se cierran las sesiones abiertas).");
		}

		var secret = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(GeneratedSecretBytes));
		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		try
		{
			using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
			{
				var bytes = Protect(secret);
				stream.Write(bytes);
				stream.Flush(flushToDisk: true);
			}
			if (!OperatingSystem.IsWindows())
				File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
			logger?.LogInformation("Se generó la clave de firma de sesiones de Quorum.Api en {Path}", path);
			return secret;
		}
		catch (IOException) when (File.Exists(path))
		{
			// Otro proceso la generó al mismo tiempo: se usa la suya.
			return Unprotect(File.ReadAllBytes(path));
		}
	}

	/// <summary>
	/// Carpeta de datos de Quorum.Api (clave de los JWT, claves de DataProtection, contraseña inicial del admin): <c>Quorum:DataDirectory</c> o,
	/// por defecto, %ProgramData%\Bassline\Quorum. La licencia del servidor la guarda el SDK de Bassline en su propia carpeta.
	/// </summary>
	public static string ResolveDataDirectory(IConfiguration configuration)
	{
		var configured = configuration["Quorum:DataDirectory"];
		return string.IsNullOrWhiteSpace(configured)
			? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Bassline", "Quorum")
			: Path.GetFullPath(configured);
	}

	/// <summary><c>Jwt:SecretKeyFile</c> o, por defecto, <c>jwt-secret.key</c> en la carpeta de datos (<see cref="ResolveDataDirectory"/>).</summary>
	public static string ResolveSecretFile(IConfiguration configuration)
	{
		var file = configuration["Jwt:SecretKeyFile"];
		if (!string.IsNullOrWhiteSpace(file))
			return Path.GetFullPath(file);
		return Path.Combine(ResolveDataDirectory(configuration), "jwt-secret.key");
	}

	/// <summary>
	/// Cadena de conexión de PostgreSQL: <c>Database:PostgreSQLConnectionString</c> o <c>ConnectionStrings:DefaultConnection</c> (la que
	/// completa el instalador del servidor). Ya no hay valores por defecto (<c>postgres/postgres</c>): sin cadena, la API no arranca y lo
	/// dice con un mensaje claro.
	/// </summary>
	public static string RequireConnectionString(IConfiguration configuration)
	{
		var cs = configuration["Database:PostgreSQLConnectionString"];
		if (string.IsNullOrWhiteSpace(cs))
			cs = configuration.GetConnectionString("DefaultConnection");
		if (string.IsNullOrWhiteSpace(cs))
			throw new InvalidOperationException(
				"Falta la cadena de conexión de PostgreSQL. El instalador del servidor la guarda en ConnectionStrings:DefaultConnection " +
				"(appsettings.json de Quorum.Api); también se puede pasar con la variable de entorno ConnectionStrings__DefaultConnection. " +
				"Ejemplo: Host=localhost;Port=5432;Database=quorum;Username=quorum;Password=<clave>");
		return cs;
	}

	private static byte[] Protect(string secret)
	{
		var plain = Encoding.UTF8.GetBytes(secret);
		return OperatingSystem.IsWindows() ? ProtectWindows(plain) : plain;
	}

	private static string Unprotect(byte[] stored) =>
		Encoding.UTF8.GetString(OperatingSystem.IsWindows() ? UnprotectWindows(stored) : stored);

	[SupportedOSPlatform("windows")]
	private static byte[] ProtectWindows(byte[] plain) => ProtectedData.Protect(plain, Entropy, DataProtectionScope.LocalMachine);

	[SupportedOSPlatform("windows")]
	private static byte[] UnprotectWindows(byte[] stored)
	{
		try
		{
			return ProtectedData.Unprotect(stored, Entropy, DataProtectionScope.LocalMachine);
		}
		catch (CryptographicException ex)
		{
			throw new InvalidOperationException("No se pudo descifrar la clave de firma de Quorum.Api (¿se copió de otro equipo?). Borrá el archivo jwt-secret.key y reiniciá el servicio.", ex);
		}
	}
}
