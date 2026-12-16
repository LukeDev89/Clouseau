using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;

namespace Quorum.Api.Infrastructure;

/// <summary>
/// Configuración que una instalación new del server has que tener sin que nadie edite archivos a hand (S-4, S-5):
/// la key de firma de los JWT se genera sola la primera vez y la chain de conexión es obligatoria (sin values de ejemplo).
/// </summary>
public static class StartupConfiguration
{
	/// <summary>Bytes aleatorios de la key de firma generated (512 bits; HS256 requires al less 256).</summary>
	public const int GeneratedSecretBytes = 64;

	/// <summary>Largo mínimo aceptado para una key configurada a hand (self criterio que Bassline.Security).</summary>
	public const int MinConfiguredSecretLength = 32;

	private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("Quorum.Api|Jwt:SecretKey|v1");

	/// <summary>
	/// Key de firma de los JWT. Si <c>Jwt:SecretKey</c> está configurada se usa esa (al less 32 caracteres). Si no, se lee la
	/// generated en la primera ejecución (<see cref="ResolveSecretFile"/>) o se genera una new de <see cref="GeneratedSecretBytes"/> bytes
	/// aleatorios y se guarda protegida: en Windows with DPAPI de máquina (only la descifra una account de ese team), en otros
	/// sistemas with permissions 600. Cambiarla (borrar el file) cierra all las sessions.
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
			// Other proceso la generó al self time: se usa la suya.
			return Unprotect(File.ReadAllBytes(path));
		}
	}

	/// <summary>
	/// Carpeta de data de Quorum.Api (key de los JWT, claves de DataProtection, contraseña initial del admin): <c>Quorum:DataDirectory</c> o,
	/// por default, %ProgramData%\Bassline\Quorum. La licencia del server la guarda el SDK de Bassline en su propia carpeta.
	/// </summary>
	public static string ResolveDataDirectory(IConfiguration configuration)
	{
		var configured = configuration["Quorum:DataDirectory"];
		return string.IsNullOrWhiteSpace(configured)
			? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Bassline", "Quorum")
			: Path.GetFullPath(configured);
	}

	/// <summary><c>Jwt:SecretKeyFile</c> o, por default, <c>jwt-secret.key</c> en la carpeta de data (<see cref="ResolveDataDirectory"/>).</summary>
	public static string ResolveSecretFile(IConfiguration configuration)
	{
		var file = configuration["Jwt:SecretKeyFile"];
		if (!string.IsNullOrWhiteSpace(file))
			return Path.GetFullPath(file);
		return Path.Combine(ResolveDataDirectory(configuration), "jwt-secret.key");
	}

	/// <summary>
	/// Chain de conexión de PostgreSQL: <c>Database:PostgreSQLConnectionString</c> o <c>ConnectionStrings:DefaultConnection</c> (la que
	/// completa el instalador del server). Ya no hay values por default (<c>postgres/postgres</c>): sin chain, la API no arranca y lo
	/// dice with un message claro.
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
