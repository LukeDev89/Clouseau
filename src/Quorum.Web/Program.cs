using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using MudBlazor;
using MudBlazor.Services;
using Quorum.Contracts.Comun;
using Quorum.Web;
using Quorum.Web.Licencia;
using Quorum.Web.Pages.Comunicacion.Componentes;
using Quorum.Web.Servicios;
using Refit;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// Licencia (cliente delegado de Quorum.Api) y cliente HTTP firmado: Licencia/RegistroDeLicencia.cs.
builder.AddQuorumLicencia();
var apiBase = RegistroDeLicencia.ApiBase(builder);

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
		.AddQuorumDeviceSigning();
}

var host = builder.Build();
var localization = host.Services.GetRequiredService<LocalizationState>();
await localization.InitializeAsync();
localization.SyncThreadCulture();
await host.RunAsync();
