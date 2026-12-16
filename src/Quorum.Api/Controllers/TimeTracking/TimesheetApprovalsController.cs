using Microsoft.AspNetCore.Authorization;
using Quorum.Contracts.Common;
using Quorum.Contracts.TimeTracking;
using Quorum.Services.TimeTracking;

namespace Quorum.Api.Controllers.TimeTracking;

/// <summary>Weeks of the team: list and detail with TimeTracking.ViewTeam or TimeTracking.Approve (checked by the service); decisions with TimeTracking.Approve.</summary>
[Route("api/hours/timesheets")]
[Authorize]
public sealed class TimesheetApprovalsController(IApprovalService approvals) : QuorumControllerBase
{
	[HttpGet]
	public async Task<ActionResult<PagedResult<TimesheetSummaryDto>>> List([FromQuery] TimesheetQuery query, CancellationToken cancellationToken) =>
		Ok(await approvals.ListAsync(query, cancellationToken));

	[HttpGet("{id:guid}")]
	public async Task<ActionResult<WeekGridDto>> Get(Guid id, CancellationToken cancellationToken) => Ok(await approvals.GetAsync(id, cancellationToken));

	[HttpPost("{id:guid}/approve")]
	[HasPermission(QuorumPermissions.TimeTracking.Approve)]
	public async Task<IActionResult> Approve(Guid id, CancellationToken cancellationToken)
	{
		await approvals.ApproveAsync(id, cancellationToken);
		return NoContent();
	}

	[HttpPost("{id:guid}/reject")]
	[HasPermission(QuorumPermissions.TimeTracking.Approve)]
	public async Task<IActionResult> Reject(Guid id, [FromBody] RejectTimesheetRequest request, CancellationToken cancellationToken)
	{
		await approvals.RejectAsync(id, request.Reason, cancellationToken);
		return NoContent();
	}

	[HttpPost("approve")]
	[HasPermission(QuorumPermissions.TimeTracking.Approve)]
	public async Task<ActionResult<BatchDecisionResult>> ApproveBatch([FromBody] BatchDecisionRequest request, CancellationToken cancellationToken) =>
		Ok(await approvals.ApproveBatchAsync(request.Ids, cancellationToken));

	[HttpPost("reject")]
	[HasPermission(QuorumPermissions.TimeTracking.Approve)]
	public async Task<ActionResult<BatchDecisionResult>> RejectBatch([FromBody] BatchDecisionRequest request, CancellationToken cancellationToken) =>
		Ok(await approvals.RejectBatchAsync(request.Ids, request.Reason ?? string.Empty, cancellationToken));
}
