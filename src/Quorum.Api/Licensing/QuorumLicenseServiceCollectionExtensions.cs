using Bassline.AspNetCore.Licensing;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Quorum.Api.Licensing;

public static class QuorumLicenseServiceCollectionExtensions
{
	/// <summary>
	/// Licencia del servidor (DelegatedServer, igual que Tecton): ciclo con Bassline, gracia sin conexión, clave aprovisionada por el instalador,
	/// middleware y asientos de los puestos (cada navegador vinculado es un puesto). Quorum solo aporta identidad, carpeta y códigos de error.
	/// </summary>
	public static IServiceCollection AddQuorumServerLicense(this IServiceCollection services, IConfiguration configuration)
	{
		services.Configure<QuorumLicenseOptions>(configuration.GetSection(QuorumLicenseOptions.SectionName));
		services.TryAddSingleton(TimeProvider.System);
		services.AddSingleton<QuorumLicenseBypass>();

		services.AddBasslineServerLicense(configuration, o =>
		{
			var quorum = configuration.GetSection(QuorumLicenseOptions.SectionName).Get<QuorumLicenseOptions>() ?? new QuorumLicenseOptions();
			o.AppId = QuorumServerLicensePolicy.AppId;
			o.LicenseFilePath = quorum.LicenseFilePath;
			o.StorageKey = quorum.ResolveStorageKey();
			o.DevBypassAppAssembly = typeof(QuorumServerLicensePolicy).Assembly;
#if DEBUG
			o.AllowDevelopmentBypass = quorum.DevBypass;
			if (string.IsNullOrWhiteSpace(o.BasslineApiBaseUrl))
				o.BasslineApiBaseUrl = configuration["BasslineAuth:ApiBaseUrl"] ?? configuration["Bassline:ApiBaseUrl"] ?? string.Empty;
#else
			o.AllowDevelopmentBypass = false;
#endif
			// Sin licencia válida, 503 a todo /api salvo api/License/* (activación y vínculo de puestos) y el estado estándar del SDK. La web
			// (archivos estáticos) se sirve siempre: así puede mostrar la pantalla de licencia.
			o.ProtectedPathPrefixes = ["/api"];
			if (!o.AdditionalExcludedPaths.Contains("/api/License", StringComparer.OrdinalIgnoreCase))
				o.AdditionalExcludedPaths.Add("/api/License");
			o.WriteUnavailableResponse = QuorumServerLicenseErrors.WriteUnavailableAsync;
			o.ConfigureAuth = (sp, auth) =>
			{
				foreach (var warning in QuorumServerLicensePolicy.Apply(auth, sp.GetRequiredService<IConfiguration>(), QuorumServerLicensePolicy.IsReleaseBuild))
					Console.Error.WriteLine("[Quorum.Api] " + warning);
				auth.LiberationFilePath = null;
			};
		});
		return services;
	}

	public static bool RequiresAdminToActivate(this ServerLicenseProvisioner provisioner, BasslineServerLicenseOptions options) =>
		!options.AllowAnonymousActivationWhenProvisioned && provisioner.IsProvisioned;
}
