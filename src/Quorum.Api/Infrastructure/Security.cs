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

/// <summary>Claims of the Quorum JWT.</summary>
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
/// Requires a permission (JWT claim <c>permission</c>, see <see cref="QuorumPermissions"/>). Without the permission the API answers 403 even if the web
/// hides the button: the rule lives on the server. With several permissions any of them is enough; the attribute can be repeated (all must be met).
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class HasPermissionAttribute(params string[] permissions) : AuthorizeAttribute(PolicyPrefix + string.Join(Separator, permissions))
{
	public const string PolicyPrefix = "perm:";
	public const char Separator = '|';

	public IReadOnlyList<string> Permissions { get; } = permissions;
}

/// <summary>Builds the policy of each permission on the fly (<c>perm:TimeTracking.Approve</c>): authenticated user with that claim (any of them).</summary>
public sealed class PermissionPolicyProvider(IOptions<AuthorizationOptions> options) : DefaultAuthorizationPolicyProvider(options)
{
	public override async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
	{
		if (!policyName.StartsWith(HasPermissionAttribute.PolicyPrefix, StringComparison.Ordinal))
			return await base.GetPolicyAsync(policyName);
		var permissions = policyName[HasPermissionAttribute.PolicyPrefix.Length..].Split(HasPermissionAttribute.Separator, StringSplitOptions.RemoveEmptyEntries);
		return new AuthorizationPolicyBuilder().RequireAuthenticatedUser().RequireClaim(QuorumPermissions.ClaimType, permissions).Build();
	}
}

/// <summary>User of the request, from the JWT claims.</summary>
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

/// <summary>Signs the JWT with the Jwt:SecretKey key (generated automatically on first run, see <see cref="StartupConfiguration"/>).</summary>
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

/// <summary>Each authenticated request checks that its session (claim sid) is still open: logging out or revoking it cuts off the JWT instantly.</summary>
public sealed class QuorumSessionValidator(IAuthService auth) : IPortalSessionValidator
{
	public async Task<bool> IsSessionValidAsync(ClaimsPrincipal principal, CancellationToken cancellationToken) =>
		Guid.TryParse(principal.FindFirst(QuorumClaims.SessionId)?.Value, out var sessionId) && await auth.IsSessionActiveAsync(sessionId, cancellationToken);
}

/// <summary>
/// While the initial (or reset) password is pending change, the user can only use api/auth/* to change it (403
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
			context.Result = ApiProblems.Result(StatusCodes.Status403Forbidden, ErrorCodes.Auth.MustChangePassword);
		}
		return Task.CompletedTask;
	}
}

/// <summary>
/// Seat identifier sent by the web: the browser MachineId is base64 of 32 bytes (with + / =); tests use text with hyphens.
/// </summary>
public static class DeviceIds
{
	public static bool IsValid(string? deviceId) =>
		!string.IsNullOrWhiteSpace(deviceId) && deviceId.Length <= 128
		&& deviceId.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' or ':' or '+' or '/' or '=');
}
