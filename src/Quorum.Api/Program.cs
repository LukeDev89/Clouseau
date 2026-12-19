using Quorum.Contracts;
using System.Runtime.Versioning;
using Bassline.AspNetCore.Licensing;
using Bassline.Security.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Quorum.Api.Workers;
using Quorum.Contracts.Errors;
using Quorum.Persistence;
using Quorum.Services;
using Quorum.Services.Absences;
using Quorum.Services.Clients;
using Quorum.Services.Communication;
using Quorum.Services.Communication.Realtime;
using Quorum.Services.Feedback;
using Quorum.Services.TimeTracking;
using Quorum.Services.Incidents;
using Quorum.Services.Inventory;
using Quorum.Services.People;
using Quorum.Services.Projects;
using Quorum.Services.Reports;
using Quorum.Services.Security;
using Quorum.Services.Settings;
using Quorum.Services.Boards;

var builder = WebApplication.CreateBuilder(args);
builder.Host.AddBasslineSerilog("Quorum.Api");
// The Bassline installer can leave the API as a Windows Service (always on for the browsers of the network); outside a service it does nothing.
builder.Services.AddWindowsService(o => o.ServiceName = "Quorum");

// Server data folder of the Bassline SDK (%ProgramData%\Bassline\ServerData\<appId>; BASSLINE_SERVER_DATA_DIR changes it):
// the .lic of the SDK, the session signing key, the DataProtection keys and the initial administrator password.
var dataDirectory = BasslineServerLicenseOptions.DefaultDataFolder(QuorumBassline.AppId);

// JWT signing key: the configured one or, on a new installation, a random one stored protected in the data folder.
using (var startupLogger = LoggerFactory.Create(l => l.AddConsole()))
{
	var jwtSecret = StartupConfiguration.EnsureJwtSecret(builder.Configuration, startupLogger.CreateLogger("Quorum.Api.Startup"));
	builder.Configuration.AddInMemoryCollection([
		new KeyValuePair<string, string?>("Jwt:SecretKey", jwtSecret),
		new KeyValuePair<string, string?>("Seed:AdminPasswordFile", builder.Configuration["Seed:AdminPasswordFile"] ?? Path.Combine(dataDirectory, "initial-admin.txt")),
	]);
}

// Persistence and core.
builder.Services.AddHttpContextAccessor();
builder.Services.AddQuorumPersistence(StartupConfiguration.RequireConnectionString(builder.Configuration));
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
builder.Services.AddQuorumCore(builder.Configuration);

// Modules: each agent registers its own in Quorum.Services/<Module>/<Module>ServiceCollectionExtensions.cs.
builder.Services
	.AddQuorumPeople()
	.AddQuorumClients()
	.AddQuorumProjects()
	.AddQuorumBoards()
	.AddQuorumHours()
	.AddQuorumAbsences()
	.AddQuorumCommunication()
	.AddQuorumReports()
	.AddQuorumFeedback()
	.AddQuorumIncidents()
	.AddQuorumInventory();

// DataProtection keys (they encrypt the mail password): in the data folder, protected with machine DPAPI on Windows.
var dataProtection = builder.Services.AddDataProtection()
	.SetApplicationName("Quorum")
	.PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(dataDirectory, "keys")));
if (OperatingSystem.IsWindows())
	ProtectWithDpapi(dataProtection);

// Authentication and permissions.
builder.Services.AddBasslineJwtAuthentication(builder.Configuration, builder.Environment.IsDevelopment());
builder.Services.AddScoped<IPortalSessionValidator, QuorumSessionValidator>();
builder.Services.AddSingleton<IAccessTokenFactory, JwtAccessTokenFactory>();
builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
builder.Services.AddAuthorization();

// Bassline (delegated server): the work is done by the SDK; Quorum declares its identity, who administers the server license and the public
// routes that keep working without it (QuorumBassline). Each linked browser is a seat.
builder.Services.AddBasslineServerLicense(builder.Configuration, o =>
{
	o.AppId = QuorumBassline.AppId;
	o.ProductName = QuorumBassline.ProductName;
	o.AnnexLicenses = QuorumBassline.AnnexLicenses;
	o.RequireAdministratorClaim(QuorumBassline.AdministratorClaimType, QuorumBassline.AdministratorClaimValue);
	foreach (var path in QuorumBassline.OpenPaths)
		o.AdditionalExcludedPaths.Add(path);
});

builder.Services.AddExceptionHandler<QuorumExceptionHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddQuorumRateLimiting(builder.Configuration);
builder.Services.AddControllers(o =>
{
	o.Filters.Add<MustChangePasswordFilter>();
	o.Filters.Add<ValidationFilter>();
});
builder.Services.AddHealthChecks();
builder.Services.AddCors(o => o.AddPolicy("dev", p => p
	.WithOrigins(builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? [])
	.AllowAnyMethod()
	// Same origin in production; if the web runs separately in development, the device signature headers are allowed.
	.WithHeaders("Authorization", "Content-Type", "Accept-Language", "X-Bassline-Sdk-Version", "X-Bassline-Device-Machine-Id", "X-Bassline-Device-Key",
		"X-Bassline-Device-Nonce", "X-Bassline-Device-Timestamp", "X-Bassline-Device-Signature")));

builder.Services.AddHostedService<MailOutboxWorker>();
builder.Services.AddHostedService<CurrencyRateUpdaterService>();

var swaggerEnabled = builder.Environment.IsDevelopment();
if (swaggerEnabled)
{
	builder.Services.AddEndpointsApiExplorer();
	builder.Services.AddSwaggerGen();
}

var app = builder.Build();

app.UseBasslineSerilog("Quorum.Api");
// First: the culture of the request (Accept-Language) also applies to the errors written by the exception handler.
app.UseQuorumRequestLocalization();
app.UseExceptionHandler();
app.UseMiddleware<SecurityHeadersMiddleware>();
if (swaggerEnabled)
{
	app.UseSwagger();
	app.UseSwaggerUI();
}

// Blazor WebAssembly web served by the same API (same origin: no CORS). Quorum:WebRoot allows serving a published build (E2E tests).
if (app.Configuration["Quorum:WebRoot"] is { Length: > 0 } webRoot)
{
	var provider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(Path.GetFullPath(webRoot));
	app.Environment.WebRootFileProvider = provider;
	app.Environment.WebRootPath = provider.Root;
}
app.UseBlazorFrameworkFiles();
app.UseStaticFiles();
app.UseRouting();
if (app.Configuration.GetSection("Cors:Origins").Get<string[]>() is { Length: > 0 })
	app.UseCors("dev");
app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();
app.UseBasslineServerLicense();

app.MapControllers();
app.MapBasslineDelegatedLicenseEndpoints();
app.MapQuorumCommunication();
app.MapHealthChecks("/health").AllowAnonymous();
// Anything not belonging to the API goes to the web (client routes); unknown /api: 404 JSON.
app.Map("/api/{**rest}", () => Results.Json(ApiProblems.Create(404, ErrorCodes.NotFound), statusCode: 404, contentType: "application/problem+json"));
app.MapFallbackToFile("index.html");

using (var scope = app.Services.CreateScope())
	await scope.ServiceProvider.GetRequiredService<IDatabaseInitializer>().InitializeAsync();

await app.RunAsync();

[SupportedOSPlatform("windows")]
static void ProtectWithDpapi(IDataProtectionBuilder builder) => builder.ProtectKeysWithDpapi(protectToLocalMachine: true);

/// <summary>Entry point exposed for tests (WebApplicationFactory).</summary>
public partial class Program
{
	protected Program()
	{
	}
}
