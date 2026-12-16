using System.Runtime.Versioning;
using Bassline.AspNetCore.Licensing;
using Bassline.Security.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Quorum.Api.Workers;
using Quorum.Persistence;
using Quorum.Services;
using Quorum.Services.Ausencias;
using Quorum.Services.Clientes;
using Quorum.Services.Comunicacion;
using Quorum.Services.Comunicacion.Realtime;
using Quorum.Services.Feedback;
using Quorum.Services.Horas;
using Quorum.Services.Incidencias;
using Quorum.Services.Inventario;
using Quorum.Services.Personas;
using Quorum.Services.Proyectos;
using Quorum.Services.Reportes;
using Quorum.Services.Seguridad;
using Quorum.Services.Sistema;
using Quorum.Services.Tableros;

var builder = WebApplication.CreateBuilder(args);
builder.Host.AddBasslineSerilog("Quorum.Api");

var dataDirectory = StartupConfiguration.ResolveDataDirectory(builder.Configuration);

// Clave de firma de los JWT: la configurada o, en una instalación nueva, una aleatoria guardada protegida en la carpeta de datos (como Tecton).
using (var startupLogger = LoggerFactory.Create(l => l.AddConsole()))
{
	var jwtSecret = StartupConfiguration.EnsureJwtSecret(builder.Configuration, startupLogger.CreateLogger("Quorum.Api.Startup"));
	builder.Configuration.AddInMemoryCollection([
		new KeyValuePair<string, string?>("Jwt:SecretKey", jwtSecret),
		new KeyValuePair<string, string?>("Seed:AdminPasswordFile", builder.Configuration["Seed:AdminPasswordFile"] ?? Path.Combine(dataDirectory, "admin-inicial.txt")),
	]);
}

// Persistencia y núcleo.
builder.Services.AddHttpContextAccessor();
builder.Services.AddQuorumPersistence(StartupConfiguration.RequireConnectionString(builder.Configuration));
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
builder.Services.AddQuorumCore(builder.Configuration);

// Módulos: cada agente registra lo suyo en Quorum.Services/<Modulo>/<Modulo>ServiceCollectionExtensions.cs.
builder.Services
	.AddQuorumPersonas()
	.AddQuorumClientes()
	.AddQuorumProyectos()
	.AddQuorumTableros()
	.AddQuorumHoras()
	.AddQuorumAusencias()
	.AddQuorumComunicacion()
	.AddQuorumReportes()
	.AddQuorumFeedback()
	.AddQuorumIncidencias()
	.AddQuorumInventario();

// Claves de DataProtection (cifran la contraseña del correo): en la carpeta de datos, protegidas con DPAPI de máquina en Windows.
var dataProtection = builder.Services.AddDataProtection()
	.SetApplicationName("Quorum")
	.PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(dataDirectory, "keys")));
if (OperatingSystem.IsWindows())
	ProtectWithDpapi(dataProtection);

// Autenticación y permisos.
builder.Services.AddBasslineJwtAuthentication(builder.Configuration, builder.Environment.IsDevelopment());
builder.Services.AddScoped<IPortalSessionValidator, QuorumSessionValidator>();
builder.Services.AddSingleton<IAccessTokenFactory, JwtAccessTokenFactory>();
builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
builder.Services.AddAuthorization();

// Licencia delegada (Bassline): esta API es el servidor delegado de Quorum; cada navegador vinculado es un puesto. El SDK trae el ciclo con
// Bassline, el middleware (licencia exigida en /api), los endpoints del DelegatedClient y el salto de desarrollo (Development + Debug).
builder.Services.AddBasslineServerLicense(builder.Configuration, o =>
{
	o.AppId = "Quorum-v1.0";
	o.ProductName = "Quorum";
	// Activa o reemplaza la licencia del servidor quien administra la configuración del sistema.
	o.IsServerAdministrator = http => Task.FromResult(http.User.HasClaim(QuorumPermissions.ClaimType, QuorumPermissions.Sistema.Configuracion));
	// El link de la planilla de servicio que recibe el cliente por correo (sin sesión) sigue andando aunque la licencia del servidor falle.
	o.AdditionalExcludedPaths.Add("/api/reportes/service-report/download");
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
	// Mismo origen en producción; si en desarrollo la web corre aparte, se permiten las cabeceras de la firma de dispositivo.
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

// Web Blazor WebAssembly servida por la misma API (mismo origen: sin CORS). Quorum:WebRoot permite servir una publicación (pruebas E2E).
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
app.MapQuorumComunicacion();
app.MapHealthChecks("/health").AllowAnonymous();
// Lo que no es de la API va a la web (rutas del cliente); /api inexistente: 404 JSON.
app.Map("/api/{**rest}", (HttpContext context) => Results.Problem(statusCode: 404, title: "Recurso inexistente.", extensions: new Dictionary<string, object?> { ["code"] = "general.noEncontrado" }));
app.MapFallbackToFile("index.html");

using (var scope = app.Services.CreateScope())
	await scope.ServiceProvider.GetRequiredService<IDatabaseInitializer>().InitializeAsync();

await app.RunAsync();

[SupportedOSPlatform("windows")]
static void ProtectWithDpapi(IDataProtectionBuilder builder) => builder.ProtectKeysWithDpapi(protectToLocalMachine: true);

/// <summary>Punto de entrada expuesto para las pruebas (WebApplicationFactory).</summary>
public partial class Program
{
	protected Program()
	{
	}
}
