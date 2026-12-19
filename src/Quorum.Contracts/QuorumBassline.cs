namespace Quorum.Contracts;

/// <summary>
/// Quorum's identity in Bassline and its license rules, in code (SDK 1.27.0). Bassline assigned the <c>AppId</c> when the app was created in
/// the creator portal. The <c>bassline.json</c> at the repository root only preloads the app form in the portal: the SDK does not read it.
/// </summary>
public static class QuorumBassline
{
	public const string AppId = "Quorum-v1.0";
	public const string ProductName = "Quorum";
	public const string ProductSubtitle = "Horas, proyectos y equipo";
	public const string StorageKey = "Quorum";
	public const string LicenseStatusRoute = "/license/status";
	public const string AppVersion = "1.0.0";

	/// <summary>Quorum does not use annex licenses.</summary>
	public const bool AnnexLicenses = false;

	/// <summary>The server administrator (activates or replaces the server license and writes to support) holds this permission claim.</summary>
	public const string AdministratorClaimType = "permission";
	public const string AdministratorClaimValue = "System.Settings";

	/// <summary>Routes that keep working while the server license is not valid.</summary>
	public static readonly string[] OpenPaths = ["/api/reports/service-report/download"];
}
