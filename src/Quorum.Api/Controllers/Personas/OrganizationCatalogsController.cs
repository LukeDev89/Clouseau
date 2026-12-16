using Microsoft.AspNetCore.Authorization;
using Quorum.Contracts.Personas;
using Quorum.Services.Personas;

namespace Quorum.Api.Controllers.Personas;

/// <summary>Job roles and seniorities (read: any user, they feed the selectors; write: Personas.Editar) and teams (Personas.Ver / Personas.Editar).</summary>
[Route("api/personas")]
[Authorize]
public sealed class OrganizationCatalogsController(IOrganizationCatalogService catalogs) : QuorumControllerBase
{
	[HttpGet("job-roles")]
	public async Task<ActionResult<IReadOnlyList<JobRoleDto>>> JobRoles(CancellationToken cancellationToken) => Ok(await catalogs.JobRolesAsync(cancellationToken));

	[HttpPost("job-roles")]
	[HasPermission(QuorumPermissions.Personas.Editar)]
	public async Task<ActionResult<JobRoleDto>> CreateJobRole([FromBody] SaveJobRoleRequest request, CancellationToken cancellationToken) =>
		Ok(await catalogs.SaveJobRoleAsync(null, request, cancellationToken));

	[HttpPut("job-roles/{id:guid}")]
	[HasPermission(QuorumPermissions.Personas.Editar)]
	public async Task<ActionResult<JobRoleDto>> UpdateJobRole(Guid id, [FromBody] SaveJobRoleRequest request, CancellationToken cancellationToken) =>
		Ok(await catalogs.SaveJobRoleAsync(id, request, cancellationToken));

	[HttpDelete("job-roles/{id:guid}")]
	[HasPermission(QuorumPermissions.Personas.Editar)]
	public async Task<IActionResult> DeleteJobRole(Guid id, CancellationToken cancellationToken)
	{
		await catalogs.DeleteJobRoleAsync(id, cancellationToken);
		return NoContent();
	}

	[HttpGet("seniorities")]
	public async Task<ActionResult<IReadOnlyList<SeniorityDto>>> Seniorities(CancellationToken cancellationToken) => Ok(await catalogs.SenioritiesAsync(cancellationToken));

	[HttpPost("seniorities")]
	[HasPermission(QuorumPermissions.Personas.Editar)]
	public async Task<ActionResult<SeniorityDto>> CreateSeniority([FromBody] SaveSeniorityRequest request, CancellationToken cancellationToken) =>
		Ok(await catalogs.SaveSeniorityAsync(null, request, cancellationToken));

	[HttpPut("seniorities/{id:guid}")]
	[HasPermission(QuorumPermissions.Personas.Editar)]
	public async Task<ActionResult<SeniorityDto>> UpdateSeniority(Guid id, [FromBody] SaveSeniorityRequest request, CancellationToken cancellationToken) =>
		Ok(await catalogs.SaveSeniorityAsync(id, request, cancellationToken));

	[HttpDelete("seniorities/{id:guid}")]
	[HasPermission(QuorumPermissions.Personas.Editar)]
	public async Task<IActionResult> DeleteSeniority(Guid id, CancellationToken cancellationToken)
	{
		await catalogs.DeleteSeniorityAsync(id, cancellationToken);
		return NoContent();
	}

	[HttpGet("teams")]
	[HasPermission(QuorumPermissions.Personas.Ver)]
	public async Task<ActionResult<IReadOnlyList<TeamListItemDto>>> Teams([FromQuery] bool includeInactive, CancellationToken cancellationToken) =>
		Ok(await catalogs.TeamsAsync(includeInactive, cancellationToken));

	[HttpGet("teams/{id:guid}")]
	[HasPermission(QuorumPermissions.Personas.Ver)]
	public async Task<ActionResult<TeamDto>> GetTeam(Guid id, CancellationToken cancellationToken) => Ok(await catalogs.GetTeamAsync(id, cancellationToken));

	[HttpPost("teams")]
	[HasPermission(QuorumPermissions.Personas.Editar)]
	public async Task<ActionResult<TeamDto>> CreateTeam([FromBody] SaveTeamRequest request, CancellationToken cancellationToken) =>
		Ok(await catalogs.SaveTeamAsync(null, request, cancellationToken));

	[HttpPut("teams/{id:guid}")]
	[HasPermission(QuorumPermissions.Personas.Editar)]
	public async Task<ActionResult<TeamDto>> UpdateTeam(Guid id, [FromBody] SaveTeamRequest request, CancellationToken cancellationToken) =>
		Ok(await catalogs.SaveTeamAsync(id, request, cancellationToken));

	[HttpDelete("teams/{id:guid}")]
	[HasPermission(QuorumPermissions.Personas.Editar)]
	public async Task<IActionResult> DeleteTeam(Guid id, CancellationToken cancellationToken)
	{
		await catalogs.DeleteTeamAsync(id, cancellationToken);
		return NoContent();
	}

	[HttpPost("teams/{id:guid}/members")]
	[HasPermission(QuorumPermissions.Personas.Editar)]
	public async Task<ActionResult<TeamMemberDto>> AddMember(Guid id, [FromBody] SaveTeamMemberRequest request, CancellationToken cancellationToken) =>
		Ok(await catalogs.SaveMemberAsync(id, null, request, cancellationToken));

	[HttpPut("teams/{id:guid}/members/{memberId:guid}")]
	[HasPermission(QuorumPermissions.Personas.Editar)]
	public async Task<ActionResult<TeamMemberDto>> UpdateMember(Guid id, Guid memberId, [FromBody] SaveTeamMemberRequest request, CancellationToken cancellationToken) =>
		Ok(await catalogs.SaveMemberAsync(id, memberId, request, cancellationToken));

	[HttpDelete("teams/{id:guid}/members/{memberId:guid}")]
	[HasPermission(QuorumPermissions.Personas.Editar)]
	public async Task<IActionResult> DeleteMember(Guid id, Guid memberId, CancellationToken cancellationToken)
	{
		await catalogs.DeleteMemberAsync(id, memberId, cancellationToken);
		return NoContent();
	}
}
