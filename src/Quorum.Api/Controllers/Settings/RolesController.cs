using Quorum.Services.Security;

namespace Quorum.Api.Controllers.Settings;

/// <summary>Configuración > Roles y permissions.</summary>
[Route("api/system/roles")]
public sealed class RolesController(IRoleService roles) : QuorumControllerBase
{
	/// <summary>Lo leen también quienes administran users (para assign roles).</summary>
	[HttpGet]
	[Microsoft.AspNetCore.Authorization.Authorize]
	public async Task<ActionResult<IReadOnlyList<RoleDto>>> List(CancellationToken cancellationToken)
	{
		if (!User.HasClaim(QuorumPermissions.ClaimType, QuorumPermissions.System.Roles) && !User.HasClaim(QuorumPermissions.ClaimType, QuorumPermissions.System.Users))
			return Forbid();
		return Ok(await roles.ListAsync(cancellationToken));
	}

	[HttpGet("permissions")]
	[HasPermission(QuorumPermissions.System.Roles)]
	public ActionResult<IReadOnlyList<PermissionGroupDto>> Permissions() => Ok(roles.PermissionGroups());

	[HttpPost]
	[HasPermission(QuorumPermissions.System.Roles)]
	public async Task<ActionResult<RoleDto>> Create([FromBody] SaveRoleRequest request, CancellationToken cancellationToken) =>
		Ok(await roles.CreateAsync(request, cancellationToken));

	[HttpPut("{id:guid}")]
	[HasPermission(QuorumPermissions.System.Roles)]
	public async Task<ActionResult<RoleDto>> Update(Guid id, [FromBody] SaveRoleRequest request, CancellationToken cancellationToken) =>
		Ok(await roles.UpdateAsync(id, request, cancellationToken));

	[HttpDelete("{id:guid}")]
	[HasPermission(QuorumPermissions.System.Roles)]
	public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
	{
		await roles.DeleteAsync(id, cancellationToken);
		return NoContent();
	}
}
