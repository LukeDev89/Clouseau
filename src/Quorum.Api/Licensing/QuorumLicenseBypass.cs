using Microsoft.Extensions.Options;

namespace Quorum.Api.Licensing;

/// <summary>
/// Salto de licencia para desarrollo y pruebas: API compilada en Debug + entorno Development o Testing + <c>QuorumLicense:DevBypass=true</c>.
/// Sin licencia ni asiento: no se usa el middleware del SDK, el login no renueva asiento y la pantalla de licencia de la web pasa directo.
/// En Release siempre es false.
/// </summary>
public sealed class QuorumLicenseBypass(IHostEnvironment environment, IOptions<QuorumLicenseOptions> options)
{
	public bool IsActive { get; } = Compute(environment, options.Value);

	public static bool Compute(IHostEnvironment environment, QuorumLicenseOptions options)
	{
#if DEBUG
		return options.DevBypass && (environment.IsDevelopment() || environment.IsEnvironment("Testing"));
#else
		_ = environment;
		_ = options;
		return false;
#endif
	}
}
