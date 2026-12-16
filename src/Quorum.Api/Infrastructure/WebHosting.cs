using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Quorum.Contracts.Errors;

namespace Quorum.Api.Infrastructure;

/// <summary>Request limits (native ASP.NET Core rate limiting, <c>RateLimiting</c> section).</summary>
public static class QuorumRateLimiting
{
	/// <summary>Policy for login, refresh and password recovery: per IP.</summary>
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
					ApiProblems.Create(429, ErrorCodes.TooManyRequests, "Demasiados pedidos seguidos. Esperá un momento y probá de nuevo."), cancellationToken);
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
/// Security headers. The CSP allows what the Blazor WebAssembly web served by the same API needs: own scripts with
/// 'wasm-unsafe-eval', inline styles (MudBlazor) and the Inter font from Google Fonts.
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
			// Swagger (only in Development) needs its own scripts.
			if (!(environment.IsDevelopment() && context.Request.Path.StartsWithSegments("/swagger")))
#pragma warning disable S7039 // 'unsafe-inline' only for styles (MudBlazor); scripts do not allow inline.
				headers.ContentSecurityPolicy = Csp;
#pragma warning restore S7039
			return Task.CompletedTask;
		});
		return next(context);
	}
}

/// <summary>Base of the Quorum controllers: route under /api and access to the current user.</summary>
[ApiController]
[Produces("application/json")]
public abstract class QuorumControllerBase : ControllerBase
{
	/// <summary>Id of the authenticated user (the [Authorize] attribute guarantees it exists).</summary>
	protected Guid CurrentUserId => Guid.TryParse(User.FindFirst(QuorumClaims.UserId)?.Value, out var id)
		? id
		: throw new UnauthorizedAccessException("Request without a user.");

	protected Guid? CurrentSessionId => Guid.TryParse(User.FindFirst(QuorumClaims.SessionId)?.Value, out var id) ? id : null;
}
