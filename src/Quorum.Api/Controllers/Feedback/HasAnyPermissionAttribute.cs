using Microsoft.AspNetCore.Mvc.Filters;
using Quorum.Contracts.Errores;

namespace Quorum.Api.Controllers.Feedback;

/// <summary>
/// Requires at least one of the permissions ([HasPermission] repeated requires all of them). Without session the [Authorize] of the controller
/// answers 401; with session and none of the permissions, 403 with the usual ProblemDetails.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class HasAnyPermissionAttribute(params string[] permissions) : Attribute, IAuthorizationFilter
{
	public IReadOnlyList<string> Permissions { get; } = permissions;

	public void OnAuthorization(AuthorizationFilterContext context)
	{
		var user = context.HttpContext.User;
		if (user.Identity?.IsAuthenticated != true)
			return;
		if (!Permissions.Any(p => user.HasClaim(QuorumPermissions.ClaimType, p)))
			context.Result = ApiProblems.Result(403, ErrorCodes.SinPermiso, "No tenés permiso para esta acción.");
	}
}
