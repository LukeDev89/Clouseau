using Bassline.AuthSDK.Configuration;
using Bassline.AuthSDK.Models;

namespace Quorum.Api.Licensing;

/// <summary>Reglas de licencia del servidor fijadas en código, por encima de appsettings y del entorno (igual que Tecton).</summary>
public static class QuorumServerLicensePolicy
{
	public const string AppId = "Quorum-v1.0";
	public const string ProductName = "Quorum";

	/// <summary>Aplica la política y devuelve avisos para el log.</summary>
	public static IReadOnlyList<string> Apply(BasslineAuthConfig auth, IConfiguration configuration, bool release)
	{
		var warnings = new List<string>();
		auth.AppId = AppId;
		auth.Topology = LicenseTopology.Standalone;
		auth.RequestTimeoutSeconds = Math.Clamp(auth.RequestTimeoutSeconds, 5, 60);

		if (release)
		{
			auth.LicenseVerification = LicenseVerificationMode.Strict;
			auth.EnableAntiTampering = true;
			var configured = configuration["BasslineAuth:ApiBaseUrl"] ?? configuration["Bassline:ApiBaseUrl"];
			if (!string.IsNullOrWhiteSpace(configured))
				warnings.Add($"BasslineAuth:ApiBaseUrl ({configured}) se ignora en Release: la licencia se valida siempre contra {BasslineAuthDefaults.ApiBaseUrl}.");
			auth.ApiBaseUrl = BasslineAuthDefaults.ApiBaseUrl;
			return warnings;
		}

		auth.LicenseVerification = string.Equals(configuration["BasslineAuth:LicenseVerification"], nameof(LicenseVerificationMode.Compatible), StringComparison.OrdinalIgnoreCase)
			? LicenseVerificationMode.Compatible
			: LicenseVerificationMode.Strict;
		auth.EnableAntiTampering = false;
		return warnings;
	}

	public static bool IsReleaseBuild =>
#if DEBUG
		false;
#else
		true;
#endif
}
