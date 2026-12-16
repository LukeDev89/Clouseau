using Quorum.Services.Seguridad;

namespace Quorum.Api.Controllers.Sistema;

/// <summary>Configuración > Roles y permisos.</summary>
[Route("api/sistema/roles")]
public sealed class RolesController(IRoleService roles) : QuorumControllerBase
{
	/// <summary>Lo leen también quienes administran usuarios (para asignar roles).</summary>
	[HttpGet]
	[Microsoft.AspNetCore.Authorization.Authorize]
	public async Task<ActionResult<IReadOnlyList<RoleDto>>> List(CancellationToken cancellationToken)
	{
		if (!User.HasClaim(QuorumPermissions.ClaimType, QuorumPermissions.Sistema.Roles) && !User.HasClaim(QuorumPermissions.ClaimType, QuorumPermissions.Sistema.Usuarios))
			return Forbid();
		return Ok(await roles.ListAsync(cancellationToken));
	}

	[HttpGet("permisos")]
	[HasPermission(QuorumPermissions.Sistema.Roles)]
	public ActionResult<IReadOnlyList<PermissionGroupDto>> Permissions() => Ok(roles.PermissionGroups());

	[HttpPost]
	[HasPermission(QuorumPermissions.Sistema.Roles)]
	public async Task<ActionResult<RoleDto>> Create([FromBody] SaveRoleRequest request, CancellationToken cancellationToken) =>
		Ok(await roles.CreateAsync(request, cancellationToken));

	[HttpPut("{id:guid}")]
	[HasPermission(QuorumPermissions.Sistema.Roles)]
	public async Task<ActionResult<RoleDto>> Update(Guid id, [FromBody] SaveRoleRequest request, CancellationToken cancellationToken) =>
		Ok(await roles.UpdateAsync(id, request, cancellationToken));

	[HttpDelete("{id:guid}")]
	[HasPermission(QuorumPermissions.Sistema.Roles)]
	public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
	{
		await roles.DeleteAsync(id, cancellationToken);
		return NoContent();
	}
}
