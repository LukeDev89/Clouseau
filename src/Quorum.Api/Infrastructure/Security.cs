using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Bassline.Security.Extensions;
using Bassline.Security.Options;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Quorum.Contracts.Errors;
using Quorum.Model.Security;
using Quorum.Services.Security;

namespace Quorum.Api.Infrastructure;

/// <summary>Claims del JWT de Quorum.</summary>
public static class QuorumClaims
{
	public const string UserId = "sub";
	public const string UserName = "username";
	public const string DisplayName = "name";
	public const string SessionId = "sid";
	public const string PersonId = "pid";
	public const string Role = "role";
	public const string MustChangeKey = "mcp";
}

/// <summary>
/// Exige un permission (claim <c>permission</c> del JWT, view <see cref="QuorumPermissions"/>). Sin el permission la API responde 403 aunque la web
/// esconda el botón: la rule vive en el server. Se can repeat (all deben cumplirse).
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class HasPermissionAttribute(string permission) : AuthorizeAttribute(PolicyPrefix + permission)
{
	public const string PolicyPrefix = "perm:";

	public string Permission { get; } = permission;
}

/// <summary>Arma al vuelo la política de each permission (<c>perm:TimeTracking.Approve</c>): user authenticated with ese claim.</summary>
public sealed class PermissionPolicyProvider(IOptions<AuthorizationOptions> options) : DefaultAuthorizationPolicyProvider(options)
{
	public override async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
	{
		if (!policyName.StartsWith(HasPermissionAttribute.PolicyPrefix, StringComparison.Ordinal))
			return await base.GetPolicyAsync(policyName);
		var permission = policyName[HasPermissionAttribute.PolicyPrefix.Length..];
		return new AuthorizationPolicyBuilder().RequireAuthenticatedUser().RequireClaim(QuorumPermissions.ClaimType, permission).Build();
	}
}

/// <summary>User del request a partir de los claims del JWT.</summary>
public sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
	private ClaimsPrincipal? Principal => accessor.HttpContext?.User;

	public Guid? UserId => GuidClaim(QuorumClaims.UserId);
	public string? UserName => Principal?.FindFirst(QuorumClaims.UserName)?.Value;
	public Guid? PersonId => GuidClaim(QuorumClaims.PersonId);
	public Guid? SessionId => GuidClaim(QuorumClaims.SessionId);
	public string? IpAddress => accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
	public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;
	public bool IsAdministrator => Principal?.FindAll(QuorumClaims.Role).Any(c => QuorumPermissions.IsAdministratorRole(c.Value)) == true;
	public IReadOnlyCollection<string> Permissions => Principal?.FindAll(QuorumPermissions.ClaimType).Select(c => c.Value).ToHashSet(StringComparer.Ordinal) ?? [];
	public bool HasPermission(string permission) => Principal?.HasClaim(QuorumPermissions.ClaimType, permission) == true;

	private Guid? GuidClaim(string type) => Guid.TryParse(Principal?.FindFirst(type)?.Value, out var id) ? id : null;
}

/// <summary>Firma el JWT with la key de Jwt:SecretKey (autogenerada en la primera ejecución, view <see cref="StartupConfiguration"/>).</summary>
public sealed class JwtAccessTokenFactory(IOptions<BasslineJwtOptions> jwt, IOptions<SecurityOptions> security, TimeProvider clock) : IAccessTokenFactory
{
	public (string Token, DateTimeOffset ExpiresAt) Create(User user, Guid sessionId, IReadOnlyCollection<string> roles, IReadOnlyCollection<string> permissions)
	{
		var options = jwt.Value;
		var now = clock.GetUtcNow();
		var expires = now.AddMinutes(Math.Max(1, security.Value.AccessTokenMinutes));
		var claims = new List<Claim>
		{
			new(QuorumClaims.UserId, user.Id.ToString()),
			new(QuorumClaims.UserName, user.UserName),
			new(QuorumClaims.DisplayName, user.DisplayName),
			new(QuorumClaims.SessionId, sessionId.ToString()),
			new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
		};
		if (user.PersonId is { } personId)
			claims.Add(new Claim(QuorumClaims.PersonId, personId.ToString()));
		if (user.MustChangePassword)
			claims.Add(new Claim(QuorumClaims.MustChangeKey, "1"));
		claims.AddRange(roles.Select(r => new Claim(QuorumClaims.Role, r)));
		claims.AddRange(permissions.Select(p => new Claim(QuorumPermissions.ClaimType, p)));

		var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.SecretKey));
		var token = new JwtSecurityToken(options.Issuer, options.Audience, claims, now.UtcDateTime, expires.UtcDateTime, new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
		return (new JwtSecurityTokenHandler().WriteToken(token), expires);
	}
}

/// <summary>Each request authenticated verifica que su sesión (claim sid) siga abierta: close sesión o revocarla corta el JWT al instante.</summary>
public sealed class QuorumSessionValidator(IAuthService auth) : IPortalSessionValidator
{
	public async Task<bool> IsSessionValidAsync(ClaimsPrincipal principal, CancellationToken cancellationToken) =>
		Guid.TryParse(principal.FindFirst(QuorumClaims.SessionId)?.Value, out var sessionId) && await auth.IsSessionActiveAsync(sessionId, cancellationToken);
}

/// <summary>
/// With la contraseña initial (o reset) pending de change, el user only can use api/auth/* to cambiarla (403
/// <see cref="ErrorCodes.Auth.MustChangePassword"/>).
/// </summary>
public sealed class MustChangePasswordFilter : IAsyncAuthorizationFilter
{
	public Task OnAuthorizationAsync(AuthorizationFilterContext context)
	{
		var user = context.HttpContext.User;
		if (user.HasClaim(QuorumClaims.MustChangeKey, "1")
			&& !context.HttpContext.Request.Path.StartsWithSegments("/api/auth", StringComparison.OrdinalIgnoreCase)
			&& !context.ActionDescriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any())
		{
			context.Result = ApiProblems.Result(StatusCodes.Status403Forbidden, ErrorCodes.Auth.MustChangePassword, "Tenés que cambiar tu contraseña antes de seguir.");
		}
		return Task.CompletedTask;
	}
}

/// <summary>
/// Identificador de puesto que manda la web: el MachineId del navegador es base64 de 32 bytes (with + / =); las pruebas usan text with guiones.
/// </summary>
public static class DeviceIds
{
	public static bool IsValid(string? deviceId) =>
		!string.IsNullOrWhiteSpace(deviceId) && deviceId.Length <= 128
		&& deviceId.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' or ':' or '+' or '/' or '=');
}
