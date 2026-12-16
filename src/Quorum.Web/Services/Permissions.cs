using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Quorum.Contracts.Security;

namespace Quorum.Web.Services;

/// <summary>
/// Página que exige al less uno de los permissions: <c>@attribute [RequirePermission(QuorumPermissions.People.View)]</c>. Sin el permission se ve
/// "sin permissions" (la API igual responde 403).
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
public sealed class RequirePermissionAttribute(params string[] permissions) : AuthorizeAttribute(PolicyPrefix + string.Join('|', permissions))
{
	public const string PolicyPrefix = "perm:";
}

/// <summary>Arma la política <c>perm:A|B</c>: user authenticated with any de los permissions.</summary>
public sealed class PermissionPolicyProvider(IOptions<AuthorizationOptions> options) : DefaultAuthorizationPolicyProvider(options)
{
	public override async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
	{
		if (!policyName.StartsWith(RequirePermissionAttribute.PolicyPrefix, StringComparison.Ordinal))
			return await base.GetPolicyAsync(policyName);
		var permissions = policyName[RequirePermissionAttribute.PolicyPrefix.Length..].Split('|', StringSplitOptions.RemoveEmptyEntries);
		return new AuthorizationPolicyBuilder()
			.RequireAuthenticatedUser()
			.RequireAssertion(ctx => permissions.Any(p => ctx.User.HasClaim(QuorumPermissions.ClaimType, p)))
			.Build();
	}
}
