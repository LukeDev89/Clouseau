using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Quorum.Contracts.Errores;

namespace Quorum.Api.Infrastructure;

/// <summary>Límites de pedidos (rate limiting nativo de ASP.NET Core, sección <c>RateLimiting</c>).</summary>
public static class QuorumRateLimiting
{
	/// <summary>Política de login, refresh y recuperación de contraseña: por IP.</summary>
	public const string AuthPolicy = "quorum-auth";

	public static IServiceCollection AddQuorumRateLimiting(this IServiceCollection services, IConfiguration configuration)
	{
		var section = configuration.GetSection("RateLimiting");
		var enabled = section.GetValue("Enabled", true);
		var authPerMinute = section.GetValue("AuthPermitPerMinute", 10);
		var globalPerMinute = section.GetValue("GlobalPermitPerMinute", 600);
		services.AddRateLimiter(limiter =>
		{
			limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
			limiter.OnRejected = async (context, cancellationToken) =>
			{
				if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
					context.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(System.Globalization.CultureInfo.InvariantCulture);
				await context.HttpContext.Response.WriteAsJsonAsync(
					ApiProblems.Create(429, ErrorCodes.DemasiadosPedidos, "Demasiados pedidos seguidos. Esperá un momento y probá de nuevo."), cancellationToken);
			};
			if (!enabled)
			{
				limiter.AddPolicy(AuthPolicy, _ => RateLimitPartition.GetNoLimiter("off"));
				return;
			}
			limiter.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
				context.Request.Path.StartsWithSegments("/api")
					? RateLimitPartition.GetFixedWindowLimiter("ip|" + Ip(context), _ => PerMinute(globalPerMinute))
					: RateLimitPartition.GetNoLimiter("static"));
			limiter.AddPolicy(AuthPolicy, context => RateLimitPartition.GetFixedWindowLimiter("auth|" + Ip(context), _ => PerMinute(authPerMinute)));
		});
		return services;
	}

	private static string Ip(HttpContext context) => context.Connection.RemoteIpAddress?.ToString() ?? "desconocida";

	private static FixedWindowRateLimiterOptions PerMinute(int permits) => new()
	{
		PermitLimit = Math.Max(1, permits),
		Window = TimeSpan.FromMinutes(1),
		QueueLimit = 0,
	};
}

/// <summary>
/// Cabeceras de seguridad. La CSP permite lo que necesita la web Blazor WebAssembly servida por la misma API: scripts propios con
/// 'wasm-unsafe-eval', estilos en línea (MudBlazor) y la fuente Inter de Google Fonts.
/// </summary>
public sealed class SecurityHeadersMiddleware(RequestDelegate next, IHostEnvironment environment)
{
	private const string Csp =
		"default-src 'self'; script-src 'self' 'wasm-unsafe-eval'; style-src 'self' 'unsafe-inline' https://fonts.googleapis.com; " +
		"font-src 'self' data: https://fonts.gstatic.com; img-src 'self' data: blob:; connect-src 'self' ws: wss: https://api.bassline.ar; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";

	public Task InvokeAsync(HttpContext context)
	{
		context.Response.OnStarting(() =>
		{
			var headers = context.Response.Headers;
			headers.XContentTypeOptions = "nosniff";
			headers.XFrameOptions = "DENY";
			headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
			headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=(), usb=()";
			// Swagger (solo en Development) necesita sus propios scripts.
			if (!(environment.IsDevelopment() && context.Request.Path.StartsWithSegments("/swagger")))
#pragma warning disable S7039 // 'unsafe-inline' solo en estilos (MudBlazor); los scripts no admiten inline.
				headers.ContentSecurityPolicy = Csp;
#pragma warning restore S7039
			return Task.CompletedTask;
		});
		return next(context);
	}
}

/// <summary>Base de los controladores de Quorum: ruta bajo /api y acceso al usuario actual.</summary>
[ApiController]
[Produces("application/json")]
public abstract class QuorumControllerBase : ControllerBase
{
	/// <summary>Id del usuario autenticado (el atributo [Authorize] garantiza que existe).</summary>
	protected Guid CurrentUserId => Guid.TryParse(User.FindFirst(QuorumClaims.UserId)?.Value, out var id)
		? id
		: throw new UnauthorizedAccessException("Pedido sin usuario.");

	protected Guid? CurrentSessionId => Guid.TryParse(User.FindFirst(QuorumClaims.SessionId)?.Value, out var id) ? id : null;
}
