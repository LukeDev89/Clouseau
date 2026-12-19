using System.Text.Json;
using System.Text.Json.Serialization;
using Bassline.AuthSDK.Extensions;
using Bassline.AuthSDK.Models;
using Bassline.AuthSDK.Security;
using Bassline.Components.Extensions;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using MudBlazor;
using MudBlazor.Services;
using Quorum.Contracts;
using Quorum.Contracts.Common;
using Quorum.Web;
using Quorum.Web.Pages.Communication.Components;
using Quorum.Web.Services;
using Refit;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// License: delegated client of Quorum.Api (the API that serves this web is the delegated server); each linked browser is a seat and signs
// the login and the session renewal with WebCrypto (AddBasslineDeviceSigning), so the web is opened over HTTPS or from localhost.
// Identity and rules are in code (QuorumBassline); the "valid license" card is shown for the minimum the SDK allows.
builder.Services.AddBasslineBlazorWasm(builder.Configuration,
	auth =>
	{
		auth.AppId = QuorumBassline.AppId;
		auth.StorageKey = QuorumBassline.StorageKey;
		auth.Topology = LicenseTopology.DelegatedClient;
		auth.AcceptAnnexLicenses = QuorumBassline.AnnexLicenses;
	},
	app =>
	{
		app.ProductName = QuorumBassline.ProductName;
		app.ProductSubtitle = QuorumBassline.ProductSubtitle;
		app.LicenseStatusRoute = QuorumBassline.LicenseStatusRoute;
		app.AppVersion = QuorumBassline.AppVersion;
		app.LicenseSuccessDelayMs = BasslineAppOptions.MinLicenseSuccessDelayMs;
	});
var apiBase = builder.HostEnvironment.BaseAddress;
builder.Services.AddTransient<AcceptLanguageHandler>();
builder.Services.AddHttpClient(AuthSession.ApiClient, c => c.BaseAddress = new Uri(apiBase))
	.AddHttpMessageHandler<AcceptLanguageHandler>()
	.AddBasslineDeviceSigning();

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
builder.Services.AddSingleton<SessionExpired>();
builder.Services.AddScoped<PageHeaderState>();
builder.Services.AddQuorumCommunicationWeb();
builder.Services.AddScoped<JwtAuthStateProvider>();
builder.Services.AddScoped<AuthenticationStateProvider>(sp => sp.GetRequiredService<JwtAuthStateProvider>());
builder.Services.AddAuthorizationCore();
builder.Services.AddSingleton<Microsoft.AspNetCore.Authorization.IAuthorizationPolicyProvider, PermissionPolicyProvider>();
builder.Services.AddTransient<AuthHeaderHandler>();
// Contact with Bassline support (SDK page /license/support): relayed by Quorum.Api with the session of the administrator.
builder.Services.AddBasslineSupportHttpClient().AddHttpMessageHandler<AuthHeaderHandler>();

// Refit clients: all the Quorum.Contracts interfaces with [QuorumApi] (a new module does not touch this list). They carry the JWT and the
// device signature of the login and the refresh, and Accept-Language with the language chosen by the user (the API answers the errors in it).
var json = new JsonSerializerOptions(JsonSerializerDefaults.Web);
json.Converters.Add(new JsonStringEnumConverter());
var refitSettings = new RefitSettings { ContentSerializer = new SystemTextJsonContentSerializer(json) };
foreach (var api in QuorumApis.All)
{
	builder.Services.AddRefitClient(api, refitSettings)
		.ConfigureHttpClient(c => c.BaseAddress = new Uri(apiBase))
		.AddHttpMessageHandler<AuthHeaderHandler>()
		.AddHttpMessageHandler<AcceptLanguageHandler>()
		.AddBasslineDeviceSigning();
}

var host = builder.Build();
var localization = host.Services.GetRequiredService<LocalizationState>();
await localization.InitializeAsync();
localization.SyncThreadCulture();
await host.RunAsync();
