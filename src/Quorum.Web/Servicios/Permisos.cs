using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Quorum.Contracts.Seguridad;

namespace Quorum.Web.Servicios;

/// <summary>
/// Página que exige al menos uno de los permisos: <c>@attribute [RequierePermiso(QuorumPermissions.Personas.Ver)]</c>. Sin el permiso se ve
/// "sin permisos" (la API igual responde 403).
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
public sealed class RequierePermisoAttribute(params string[] permisos) : AuthorizeAttribute(PolicyPrefix + string.Join('|', permisos))
{
	public const string PolicyPrefix = "perm:";
}

/// <summary>Arma la política <c>perm:A|B</c>: usuario autenticado con alguno de los permisos.</summary>
public sealed class PermisoPolicyProvider(IOptions<AuthorizationOptions> options) : DefaultAuthorizationPolicyProvider(options)
{
	public override async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
	{
		if (!policyName.StartsWith(RequierePermisoAttribute.PolicyPrefix, StringComparison.Ordinal))
			return await base.GetPolicyAsync(policyName);
		var permisos = policyName[RequierePermisoAttribute.PolicyPrefix.Length..].Split('|', StringSplitOptions.RemoveEmptyEntries);
		return new AuthorizationPolicyBuilder()
			.RequireAuthenticatedUser()
			.RequireAssertion(ctx => permisos.Any(p => ctx.User.HasClaim(QuorumPermissions.ClaimType, p)))
			.Build();
	}
}
