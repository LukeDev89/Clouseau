using Microsoft.AspNetCore.Authorization;
using Quorum.Contracts.Common;
using Quorum.Contracts.Boards;
using Quorum.Services.Common;
using Quorum.Services.Boards;

namespace Quorum.Api.Controllers.Boards;

/// <summary>Activity types, internal tasks of a project and "My tasks" (routes under /api/boards).</summary>
[Route("api/boards")]
[Authorize]
public sealed class WorkItemsController(IActivityTypeService activityTypes, IInternalTaskService internalTasks, IMyTasksService myTasks) : QuorumControllerBase
{
	/// <summary>Any user reads them (the timesheet needs them).</summary>
	[HttpGet("activity-types")]
	public async Task<ActionResult<IReadOnlyList<ActivityTypeDto>>> ListActivityTypes([FromQuery] bool includeInactive, CancellationToken cancellationToken) =>
		Ok(await activityTypes.ListAsync(includeInactive, cancellationToken));

	[HttpPost("activity-types")]
	[HasPermission(QuorumPermissions.System.Settings)]
	public async Task<ActionResult<ActivityTypeDto>> CreateActivityType([FromBody] SaveActivityTypeRequest request, CancellationToken cancellationToken) =>
		Ok(await activityTypes.CreateAsync(request, cancellationToken));

	[HttpPut("activity-types/{id:guid}")]
	[HasPermission(QuorumPermissions.System.Settings)]
	public async Task<ActionResult<ActivityTypeDto>> UpdateActivityType(Guid id, [FromBody] SaveActivityTypeRequest request, CancellationToken cancellationToken) =>
		Ok(await activityTypes.UpdateAsync(id, request, cancellationToken));

	[HttpDelete("activity-types/{id:guid}")]
	[HasPermission(QuorumPermissions.System.Settings)]
	public async Task<IActionResult> DeleteActivityType(Guid id, CancellationToken cancellationToken)
	{
		await activityTypes.DeleteAsync(id, cancellationToken);
		return NoContent();
	}

	[HttpGet("projects/{projectId:guid}/internal-tasks")]
	public async Task<ActionResult<PagedResult<WorkItemDto>>> ListInternalTasks(Guid projectId, [FromQuery] InternalTaskQuery query, CancellationToken cancellationToken) =>
		Ok(await internalTasks.ListAsync(projectId, query, ManageAllTasks(), cancellationToken));

	[HttpPost("projects/{projectId:guid}/internal-tasks")]
	public async Task<ActionResult<WorkItemDto>> CreateInternalTask(Guid projectId, [FromBody] SaveInternalTaskRequest request, CancellationToken cancellationToken) =>
		Ok(await internalTasks.CreateAsync(projectId, request, ManageAllTasks(), cancellationToken));

	[HttpPut("internal-tasks/{id:guid}")]
	public async Task<ActionResult<WorkItemDto>> UpdateInternalTask(Guid id, [FromBody] SaveInternalTaskRequest request, CancellationToken cancellationToken) =>
		Ok(await internalTasks.UpdateAsync(id, request, ManageAllTasks(), cancellationToken));

	[HttpDelete("internal-tasks/{id:guid}")]
	public async Task<IActionResult> DeleteInternalTask(Guid id, CancellationToken cancellationToken)
	{
		await internalTasks.DeleteAsync(id, ManageAllTasks(), cancellationToken);
		return NoContent();
	}

	/// <summary>Work items assigned to the current person (active, current sprint first), with search. For the timesheet side panel.</summary>
	[HttpGet("my-tasks")]
	[HasPermission(QuorumPermissions.TimeTracking.Log)]
	public async Task<ActionResult<PagedResult<MyTaskDto>>> MyTasks([FromQuery] MyTasksQuery query, CancellationToken cancellationToken) =>
		Ok(await myTasks.ListAsync(query, cancellationToken));

	/// <summary>
	/// Internal tasks: Boards.ConfigureAll manages every project; Boards.Configure or Projects.Edit only the projects the user manages or that belong
	/// to a team they lead (checked by the service).
	/// </summary>
	private bool ManageAllTasks()
	{
		if (User.HasClaim(QuorumPermissions.ClaimType, QuorumPermissions.Boards.ConfigureAll))
			return true;
		if (User.HasClaim(QuorumPermissions.ClaimType, QuorumPermissions.Boards.Configure) || User.HasClaim(QuorumPermissions.ClaimType, QuorumPermissions.Projects.Edit))
			return false;
		throw new ForbiddenException();
	}
}
