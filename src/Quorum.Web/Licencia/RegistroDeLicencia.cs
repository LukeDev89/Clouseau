using Bassline.AuthSDK.Models;
using Bassline.AuthSDK.Security;
using Bassline.Components.Auth;
using Bassline.Components.Extensions;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

namespace Quorum.Web.Licencia;

/// <summary>
/// Licencia de la web: cliente delegado (DelegatedClient, Bassline 1.22.0). La API de Quorum es el servidor delegado: valida su licencia con
/// Bassline y reparte los puestos; cada navegador vinculado es un puesto. El navegador firma con WebCrypto (clave no extraíble en IndexedDB):
/// la web tiene que abrirse con HTTPS o desde localhost. Lo único de licencia en la web vive en este archivo.
/// </summary>
public static class RegistroDeLicencia
{
	public const string AppId = "Quorum-v1.0";
	public const string StorageKey = "QuorumWeb";
	public const string ProductName = "Quorum";
	public const string AppVersion = "1.0.0";

	/// <summary>Cliente HTTP de la API con la firma de dispositivo del login y del refresco (PROTOCOL §26.7).</summary>
	public const string ApiClient = "QuorumApi";

	public static string ApiBase(WebAssemblyHostBuilder builder) => builder.HostEnvironment.BaseAddress;

	public static IServiceCollection AddQuorumLicencia(this WebAssemblyHostBuilder builder)
	{
		var apiBase = ApiBase(builder);
		builder.Services.AddBasslineBlazorWasm(builder.Configuration, auth =>
		{
			auth.AppId = AppId;
			auth.StorageKey = StorageKey;
			auth.Topology = LicenseTopology.DelegatedClient;
			auth.DelegatedApiBaseUrl = apiBase;
		}, app =>
		{
			app.ProductName = ProductName;
			app.ProductSubtitle = "Horas, proyectos y equipo";
			app.LoginRoute = "/login";
			app.LicenseRoute = "/license";
			app.AppVersion = AppVersion;
		}, notice =>
		{
			notice.HostKind = BasslineUpdateHostKind.Web;
			notice.LocalVersion = AppVersion;
		});
		builder.Services.AddHttpClient(ApiClient, c => c.BaseAddress = new Uri(apiBase))
			.AddBasslineDeviceSigning(DeviceSignedRoute.OperatorLogin(), DeviceSignedRoute.SessionRefresh());
		return builder.Services;
	}

	/// <summary>Firma de dispositivo para los clientes Refit (login y refresco van firmados).</summary>
	public static IHttpClientBuilder AddQuorumDeviceSigning(this IHttpClientBuilder client) =>
		client.AddBasslineDeviceSigning(DeviceSignedRoute.OperatorLogin(), DeviceSignedRoute.SessionRefresh());
}
