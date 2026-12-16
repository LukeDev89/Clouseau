namespace Quorum.Api.Licensing;

/// <summary>
/// Datos del producto para la licencia del servidor (sección <c>QuorumLicense</c>): carpeta de datos, clave del almacenamiento seguro y salto
/// de desarrollo. El ciclo, los intervalos y la gracia sin conexión son del SDK (BasslineServerLicense).
/// </summary>
public sealed class QuorumLicenseOptions
{
	public const string SectionName = "QuorumLicense";
	public const string DefaultStorageKey = "Quorum";

	/// <summary>Carpeta del .lic, de la clave de los JWT, de las claves de DataProtection y de la contraseña inicial. Por defecto %ProgramData%\Bassline\Quorum\servidor.</summary>
	public string? DataDirectory { get; set; }

	/// <summary>Clave del almacenamiento seguro (DPAPI). Solo se respeta en Debug (pruebas); en Release es fija.</summary>
	public string? StorageKey { get; set; }

	/// <summary>
	/// Solo Debug y entorno Development o Testing: la API no exige licencia ni asiento (desarrollo y pruebas sin Bassline). En Release el código
	/// que lo lee no se compila.
	/// </summary>
	public bool DevBypass { get; set; }

	public static string ResolveDataDirectory(string? configured) =>
		string.IsNullOrWhiteSpace(configured)
			? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Bassline", "Quorum", "servidor")
			: Path.GetFullPath(configured);

	public string LicenseFilePath => Path.Combine(ResolveDataDirectory(DataDirectory), "quorum-servidor.lic");

	public string ResolveStorageKey()
	{
#if DEBUG
		if (!string.IsNullOrWhiteSpace(StorageKey))
			return StorageKey;
#endif
		return DefaultStorageKey;
	}
}
