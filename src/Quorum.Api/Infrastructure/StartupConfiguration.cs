using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;

namespace Quorum.Api.Infrastructure;

/// <summary>
/// Configuration a new server installation must have without anyone editing files by hand (S-4, S-5):
/// the JWT signing key is generated automatically the first time and the connection string is mandatory (no sample values).
/// </summary>
public static class StartupConfiguration
{
	/// <summary>Random bytes of the generated signing key (512 bits; HS256 requires at least 256).</summary>
	public const int GeneratedSecretBytes = 64;

	/// <summary>Minimum length accepted for a key configured by hand (same criterion as Bassline.Security).</summary>
	public const int MinConfiguredSecretLength = 32;

	private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("Quorum.Api|Jwt:SecretKey|v1");

	/// <summary>
	/// JWT signing key. If <c>Jwt:SecretKey</c> is configured, that one is used (at least 32 characters). Otherwise the one
	/// generated on first run is read (<see cref="ResolveSecretFile"/>), or a new one of <see cref="GeneratedSecretBytes"/> random bytes
	/// is generated and stored protected: on Windows with machine DPAPI (only an account on that machine can decrypt it), on other
	/// systems with permissions 600. Changing it (deleting the file) closes all sessions.
	/// </summary>
	public static string EnsureJwtSecret(IConfiguration configuration, ILogger? logger = null)
	{
		var configured = configuration["Jwt:SecretKey"];
		if (!string.IsNullOrWhiteSpace(configured))
		{
			if (configured.Length < MinConfiguredSecretLength)
				throw new InvalidOperationException(
					$"Jwt:SecretKey is too short ({configured.Length} characters; at least {MinConfiguredSecretLength} are required). " +
					"Leave it empty so Quorum.Api generates and stores a secure key, or set a long random key.");
			return configured;
		}

		var path = ResolveSecretFile(configuration);
		if (File.Exists(path))
		{
			var stored = Unprotect(File.ReadAllBytes(path));
			if (stored.Length >= MinConfiguredSecretLength)
				return stored;
			throw new InvalidOperationException($"The signing key stored in {path} is corrupted. Delete the file and restart Quorum.Api to generate a new one (open sessions will be closed).");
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
			logger?.LogInformation("Generated the Quorum.Api session signing key at {Path}", path);
			return secret;
		}
		catch (IOException) when (File.Exists(path))
		{
			// Another process generated it at the same time: use that one.
			return Unprotect(File.ReadAllBytes(path));
		}
	}

	/// <summary>
	/// Quorum.Api data folder (JWT key, DataProtection keys, initial admin password): <c>Quorum:DataDirectory</c> or,
	/// by default, %ProgramData%\Bassline\Quorum. The server license is stored by the Bassline SDK in its own folder.
	/// </summary>
	public static string ResolveDataDirectory(IConfiguration configuration)
	{
		var configured = configuration["Quorum:DataDirectory"];
		return string.IsNullOrWhiteSpace(configured)
			? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Bassline", "Quorum")
			: Path.GetFullPath(configured);
	}

	/// <summary><c>Jwt:SecretKeyFile</c> or, by default, <c>jwt-secret.key</c> in the data folder (<see cref="ResolveDataDirectory"/>).</summary>
	public static string ResolveSecretFile(IConfiguration configuration)
	{
		var file = configuration["Jwt:SecretKeyFile"];
		if (!string.IsNullOrWhiteSpace(file))
			return Path.GetFullPath(file);
		return Path.Combine(ResolveDataDirectory(configuration), "jwt-secret.key");
	}

	/// <summary>
	/// PostgreSQL connection string: <c>Database:PostgreSQLConnectionString</c> or <c>ConnectionStrings:DefaultConnection</c> (the one
	/// the server installer fills in). There are no longer default values (<c>postgres/postgres</c>): without a connection string, the API
	/// does not start and says so with a clear message.
	/// </summary>
	public static string RequireConnectionString(IConfiguration configuration)
	{
		var cs = configuration["Database:PostgreSQLConnectionString"];
		if (string.IsNullOrWhiteSpace(cs))
			cs = configuration.GetConnectionString("DefaultConnection");
		if (string.IsNullOrWhiteSpace(cs))
			throw new InvalidOperationException(
				"The PostgreSQL connection string is missing. The server installer stores it in ConnectionStrings:DefaultConnection " +
				"(Quorum.Api appsettings.json); it can also be passed with the ConnectionStrings__DefaultConnection environment variable. " +
				"Example: Host=localhost;Port=5432;Database=quorum;Username=quorum;Password=<password>");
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
			throw new InvalidOperationException("Could not decrypt the Quorum.Api signing key (was it copied from another machine?). Delete the jwt-secret.key file and restart the service.", ex);
		}
	}
}
