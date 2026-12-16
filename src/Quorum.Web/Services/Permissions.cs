using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Quorum.Contracts.Security;

namespace Quorum.Web.Services;

/// <summary>
/// Page that requires at least one of the permissions: <c>@attribute [RequirePermission(QuorumPermissions.People.View)]</c>. Without the permission
/// "no permissions" is shown (the API answers 403 anyway).
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
public sealed class RequirePermissionAttribute(params string[] permissions) : AuthorizeAttribute(PolicyPrefix + string.Join('|', permissions))
{
	public const string PolicyPrefix = "perm:";
}

/// <summary>Builds the <c>perm:A|B</c> policy: an authenticated user with any of the permissions.</summary>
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
