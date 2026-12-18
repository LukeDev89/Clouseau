using Microsoft.AspNetCore.Authorization;
using Quorum.Contracts.Common;
using Quorum.Contracts.Projects;
using Quorum.Services.Common;
using Quorum.Services.Projects;

namespace Quorum.Api.Controllers.Projects;

/// <summary>
/// Projects module (routes under /api/projects). Reading needs Projects.View, Projects.Edit or Rag.View (same as the menu) and the service
/// filters by visibility; editing and assigning are checked per project (manager of the project or Administrator).
/// </summary>
[Route("api/projects")]
[Authorize]
public sealed class ProjectsController(IProjectService projects, IOccupancyService occupancy, ICurrentUser currentUser) : QuorumControllerBase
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
	[HasPermission(QuorumPermissions.Projects.Edit)]
	public async Task<ActionResult<ProjectDto>> Create([FromBody] SaveProjectRequest request, CancellationToken cancellationToken) =>
		Ok(await projects.CreateAsync(request, cancellationToken));

	[HttpPut("{id:guid}")]
	[HasPermission(QuorumPermissions.Projects.Edit)]
	public async Task<ActionResult<ProjectDto>> Update(Guid id, [FromBody] SaveProjectRequest request, CancellationToken cancellationToken) =>
		Ok(await projects.UpdateAsync(id, request, cancellationToken));

	[HttpDelete("{id:guid}")]
	[HasPermission(QuorumPermissions.Projects.Edit)]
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
	[HasPermission(QuorumPermissions.Projects.Assign)]
	public async Task<ActionResult<AssignmentDto>> AddAssignment(Guid id, [FromBody] SaveAssignmentRequest request, CancellationToken cancellationToken) =>
		Ok(await projects.SaveAssignmentAsync(id, null, request, cancellationToken));

	[HttpPut("{id:guid}/assignments/{assignmentId:guid}")]
	[HasPermission(QuorumPermissions.Projects.Assign)]
	public async Task<ActionResult<AssignmentDto>> UpdateAssignment(Guid id, Guid assignmentId, [FromBody] SaveAssignmentRequest request, CancellationToken cancellationToken) =>
		Ok(await projects.SaveAssignmentAsync(id, assignmentId, request, cancellationToken));

	[HttpDelete("{id:guid}/assignments/{assignmentId:guid}")]
	[HasPermission(QuorumPermissions.Projects.Assign)]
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

	/// <summary>Team occupancy for the Team page (the service checks the permissions and the visibility).</summary>
	[HttpGet("occupancy")]
	public async Task<ActionResult<TeamOccupancyDto>> Occupancy([FromQuery] int year, [FromQuery] int month, CancellationToken cancellationToken) =>
		Ok(await occupancy.TeamAsync(year, month, cancellationToken));

	private void EnsureRead()
	{
		if (!currentUser.IsAdministrator && !currentUser.HasPermission(QuorumPermissions.Projects.View)
			&& !currentUser.HasPermission(QuorumPermissions.Projects.Edit) && !currentUser.HasPermission(QuorumPermissions.Rag.View))
			throw new ForbiddenException();
	}
}
