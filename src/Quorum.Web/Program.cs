using System.Text.Json;
using System.Text.Json.Serialization;
using Bassline.AuthSDK.Models;
using Bassline.AuthSDK.Security;
using Bassline.Components.Extensions;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using MudBlazor;
using MudBlazor.Services;
using Quorum.Contracts.Comun;
using Quorum.Web;
using Quorum.Web.Pages.Comunicacion.Componentes;
using Quorum.Web.Servicios;
using Refit;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// Licencia: cliente delegado de Quorum.Api (la API que sirve esta web es el servidor delegado); cada navegador vinculado es un puesto y firma
// con WebCrypto el login y la renovación de la sesión (AddBasslineDeviceSigning), así que la web se abre con HTTPS o desde localhost.
builder.Services.AddBasslineBlazorWasm(builder.Configuration, auth =>
{
	auth.AppId = "Quorum-v1.0";
	auth.Topology = LicenseTopology.DelegatedClient;
	auth.AcceptAnnexLicenses = false;
}, app =>
{
	app.ProductName = "Quorum";
	// La tarjeta de "licencia válida" dice "Redirigiendo al inicio de sesión" aunque haya sesión: se muestra lo mínimo que permite el SDK
	// para que una recarga (F5) vuelva enseguida a la página.
	app.LicenseSuccessDelayMs = BasslineAppOptions.MinLicenseSuccessDelayMs;
});
var apiBase = builder.HostEnvironment.BaseAddress;
builder.Services.AddHttpClient(AuthSession.ApiClient, c => c.BaseAddress = new Uri(apiBase)).AddBasslineDeviceSigning();

builder.Services.AddMudServices(o =>
{
	o.SnackbarConfiguration.PositionClass = Defaults.Classes.Position.BottomRight;
	o.SnackbarConfiguration.VisibleStateDuration = 4000;
	o.SnackbarConfiguration.SnackbarVariant = Variant.Filled;
	o.SnackbarConfiguration.PreventDuplicates = true;
});
builder.Services.AddLocalization();
builder.Services.AddSingleton<LocalizationState>();
builder.Services.AddSingleton<AuthSession>();
builder.Services.AddSingleton<SesionVencida>();
builder.Services.AddScoped<EncabezadoPagina>();
builder.Services.AddQuorumComunicacionWeb();
builder.Services.AddScoped<JwtAuthStateProvider>();
builder.Services.AddScoped<AuthenticationStateProvider>(sp => sp.GetRequiredService<JwtAuthStateProvider>());
builder.Services.AddAuthorizationCore();
builder.Services.AddSingleton<Microsoft.AspNetCore.Authorization.IAuthorizationPolicyProvider, PermisoPolicyProvider>();
builder.Services.AddTransient<AuthHeaderHandler>();

// Clientes Refit: todas las interfaces de Quorum.Contracts con [QuorumApi] (un módulo nuevo no toca esta lista). Llevan el JWT y la firma
// de dispositivo del login y del refresco.
var json = new JsonSerializerOptions(JsonSerializerDefaults.Web);
json.Converters.Add(new JsonStringEnumConverter());
var refitSettings = new RefitSettings { ContentSerializer = new SystemTextJsonContentSerializer(json) };
foreach (var api in QuorumApis.All)
{
	builder.Services.AddRefitClient(api, refitSettings)
		.ConfigureHttpClient(c => c.BaseAddress = new Uri(apiBase))
		.AddHttpMessageHandler<AuthHeaderHandler>()
		.AddBasslineDeviceSigning();
}

var host = builder.Build();
var localization = host.Services.GetRequiredService<LocalizationState>();
await localization.InitializeAsync();
localization.SyncThreadCulture();
await host.RunAsync();
