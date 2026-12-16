using Microsoft.AspNetCore.Authorization;
using Quorum.Contracts.Comun;
using Quorum.Contracts.Proyectos;
using Quorum.Services.Comun;
using Quorum.Services.Proyectos;

namespace Quorum.Api.Controllers.Proyectos;

/// <summary>
/// Módulo Proyectos (rutas bajo /api/proyectos). Reading needs Proyectos.Ver, Proyectos.Editar or Rag.Ver (same as the menu) and the service
/// filters by visibility; editing and assigning are checked per project (manager of the project or Administrator).
/// </summary>
[Route("api/proyectos")]
[Authorize]
public sealed class ProyectosController(IProjectService projects, IOccupancyService occupancy, ICurrentUser currentUser) : QuorumControllerBase
{
	[HttpGet]
	public async Task<ActionResult<PagedResult<ProjectListItemDto>>> List([FromQuery] ProjectQuery query, CancellationToken cancellationToken)
	{
		EnsureRead();
		return Ok(await projects.ListAsync(query, cancellationToken));
	}

	[HttpGet("{id:guid}")]
	public async Task<ActionResult<ProjectDto>> Get(Guid id, CancellationToken cancellationToken)
	{
		EnsureRead();
		return Ok(await projects.GetAsync(id, cancellationToken));
	}

	[HttpPost]
	[HasPermission(QuorumPermissions.Proyectos.Editar)]
	public async Task<ActionResult<ProjectDto>> Create([FromBody] SaveProjectRequest request, CancellationToken cancellationToken) =>
		Ok(await projects.CreateAsync(request, cancellationToken));

	[HttpPut("{id:guid}")]
	[HasPermission(QuorumPermissions.Proyectos.Editar)]
	public async Task<ActionResult<ProjectDto>> Update(Guid id, [FromBody] SaveProjectRequest request, CancellationToken cancellationToken) =>
		Ok(await projects.UpdateAsync(id, request, cancellationToken));

	[HttpDelete("{id:guid}")]
	[HasPermission(QuorumPermissions.Proyectos.Editar)]
	public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
	{
		await projects.DeleteAsync(id, cancellationToken);
		return NoContent();
	}

	[HttpGet("{id:guid}/assignments")]
	public async Task<ActionResult<IReadOnlyList<AssignmentDto>>> Assignments(Guid id, CancellationToken cancellationToken)
	{
		EnsureRead();
		return Ok(await projects.AssignmentsAsync(id, cancellationToken));
	}

	[HttpPost("{id:guid}/assignments")]
	[HasPermission(QuorumPermissions.Proyectos.Asignar)]
	public async Task<ActionResult<AssignmentDto>> AddAssignment(Guid id, [FromBody] SaveAssignmentRequest request, CancellationToken cancellationToken) =>
		Ok(await projects.SaveAssignmentAsync(id, null, request, cancellationToken));

	[HttpPut("{id:guid}/assignments/{assignmentId:guid}")]
	[HasPermission(QuorumPermissions.Proyectos.Asignar)]
	public async Task<ActionResult<AssignmentDto>> UpdateAssignment(Guid id, Guid assignmentId, [FromBody] SaveAssignmentRequest request, CancellationToken cancellationToken) =>
		Ok(await projects.SaveAssignmentAsync(id, assignmentId, request, cancellationToken));

	[HttpDelete("{id:guid}/assignments/{assignmentId:guid}")]
	[HasPermission(QuorumPermissions.Proyectos.Asignar)]
	public async Task<IActionResult> DeleteAssignment(Guid id, Guid assignmentId, CancellationToken cancellationToken)
	{
		await projects.DeleteAssignmentAsync(id, assignmentId, cancellationToken);
		return NoContent();
	}

	[HttpGet("{id:guid}/hours-summary")]
	public async Task<ActionResult<ProjectHoursSummaryDto>> HoursSummary(Guid id, CancellationToken cancellationToken)
	{
		EnsureRead();
		return Ok(await projects.HoursSummaryAsync(id, cancellationToken));
	}

	/// <summary>Team occupancy for the Equipo page (the service checks the permissions and the visibility).</summary>
	[HttpGet("occupancy")]
	public async Task<ActionResult<TeamOccupancyDto>> Occupancy([FromQuery] int year, [FromQuery] int month, CancellationToken cancellationToken) =>
		Ok(await occupancy.TeamAsync(year, month, cancellationToken));

	private void EnsureRead()
	{
		if (!currentUser.IsAdministrator && !currentUser.HasPermission(QuorumPermissions.Proyectos.Ver)
			&& !currentUser.HasPermission(QuorumPermissions.Proyectos.Editar) && !currentUser.HasPermission(QuorumPermissions.Rag.Ver))
			throw new ForbiddenException();
	}
}
