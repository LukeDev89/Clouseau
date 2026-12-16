using System.Runtime.Versioning;
using Bassline.AspNetCore.Licensing;
using Bassline.Security.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Quorum.Api.Workers;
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

var dataDirectory = StartupConfiguration.ResolveDataDirectory(builder.Configuration);

// Key de firma de los JWT: la configurada o, en una instalación new, una aleatoria saved protegida en la carpeta de data (como Tecton).
using (var startupLogger = LoggerFactory.Create(l => l.AddConsole()))
{
	var jwtSecret = StartupConfiguration.EnsureJwtSecret(builder.Configuration, startupLogger.CreateLogger("Quorum.Api.Startup"));
	builder.Configuration.AddInMemoryCollection([
		new KeyValuePair<string, string?>("Jwt:SecretKey", jwtSecret),
		new KeyValuePair<string, string?>("Seed:AdminPasswordFile", builder.Configuration["Seed:AdminPasswordFile"] ?? Path.Combine(dataDirectory, "initial-admin.txt")),
	]);
}

// Persistencia y núcleo.
builder.Services.AddHttpContextAccessor();
builder.Services.AddQuorumPersistence(StartupConfiguration.RequireConnectionString(builder.Configuration));
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
builder.Services.AddQuorumCore(builder.Configuration);

// Módulos: each agente registra lo suyo en Quorum.Services/<Modulo>/<Modulo>ServiceCollectionExtensions.cs.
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

// Claves de DataProtection (cifran la contraseña del mail): en la carpeta de data, protegidas with DPAPI de máquina en Windows.
var dataProtection = builder.Services.AddDataProtection()
	.SetApplicationName("Quorum")
	.PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(dataDirectory, "keys")));
if (OperatingSystem.IsWindows())
	ProtectWithDpapi(dataProtection);

// Autenticación y permissions.
builder.Services.AddBasslineJwtAuthentication(builder.Configuration, builder.Environment.IsDevelopment());
builder.Services.AddScoped<IPortalSessionValidator, QuorumSessionValidator>();
builder.Services.AddSingleton<IAccessTokenFactory, JwtAccessTokenFactory>();
builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
builder.Services.AddAuthorization();

// Licencia delegada (Bassline): isOn API es el server delegado de Quorum; each navegador vinculado es un puesto. El SDK trae el cycle with
// Bassline, el middleware (licencia exigida en /api), los endpoints del DelegatedClient y el salto de desarrollo (Development + Debug).
builder.Services.AddBasslineServerLicense(builder.Configuration, o =>
{
	o.AppId = "Quorum-v1.0";
	o.ProductName = "Quorum";
	// Active o reemplaza la licencia del server quien administra la configuración del system.
	o.IsServerAdministrator = http => Task.FromResult(http.User.HasClaim(QuorumPermissions.ClaimType, QuorumPermissions.System.Settings));
	// El link de la sheet de servicio que recibe el client por mail (sin sesión) sigue andando aunque la licencia del server falle.
	o.AdditionalExcludedPaths.Add("/api/reports/service-report/download");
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
	// Self source en producción; si en desarrollo la web corre aparte, se permiten las cabeceras de la firma de dispositivo.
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
app.UseExceptionHandler();
app.UseMiddleware<SecurityHeadersMiddleware>();
if (swaggerEnabled)
{
	app.UseSwagger();
	app.UseSwaggerUI();
}

// Web Blazor WebAssembly servida por la misma API (self source: sin CORS). Quorum:WebRoot allows servir una publicación (pruebas E2E).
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
// Lo que no es de la API va a la web (rutas del client); /api unknown: 404 JSON.
app.Map("/api/{**rest}", (HttpContext context) => Results.Problem(statusCode: 404, title: "Recurso inexistente.", extensions: new Dictionary<string, object?> { ["code"] = "general.notFound" }));
app.MapFallbackToFile("index.html");

using (var scope = app.Services.CreateScope())
	await scope.ServiceProvider.GetRequiredService<IDatabaseInitializer>().InitializeAsync();

await app.RunAsync();

[SupportedOSPlatform("windows")]
static void ProtectWithDpapi(IDataProtectionBuilder builder) => builder.ProtectKeysWithDpapi(protectToLocalMachine: true);

/// <summary>Point de entrada expuesto para las pruebas (WebApplicationFactory).</summary>
public partial class Program
{
	protected Program()
	{
	}
}
