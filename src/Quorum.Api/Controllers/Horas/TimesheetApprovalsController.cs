using Microsoft.AspNetCore.Authorization;
using Quorum.Contracts.Comun;
using Quorum.Contracts.Horas;
using Quorum.Services.Horas;

namespace Quorum.Api.Controllers.Horas;

/// <summary>Weeks of the team: list and detail with Horas.VerEquipo or Horas.Aprobar (checked by the service); decisions with Horas.Aprobar.</summary>
[Route("api/horas/timesheets")]
[Authorize]
public sealed class TimesheetApprovalsController(IApprovalService approvals) : QuorumControllerBase
{
	[HttpGet]
	public async Task<ActionResult<PagedResult<TimesheetSummaryDto>>> List([FromQuery] TimesheetQuery query, CancellationToken cancellationToken) =>
		Ok(await approvals.ListAsync(query, cancellationToken));

	[HttpGet("{id:guid}")]
	public async Task<ActionResult<WeekGridDto>> Get(Guid id, CancellationToken cancellationToken) => Ok(await approvals.GetAsync(id, cancellationToken));

	[HttpPost("{id:guid}/approve")]
	[HasPermission(QuorumPermissions.Horas.Aprobar)]
	public async Task<IActionResult> Approve(Guid id, CancellationToken cancellationToken)
	{
		await approvals.ApproveAsync(id, cancellationToken);
		return NoContent();
	}

	[HttpPost("{id:guid}/reject")]
	[HasPermission(QuorumPermissions.Horas.Aprobar)]
	public async Task<IActionResult> Reject(Guid id, [FromBody] RejectTimesheetRequest request, CancellationToken cancellationToken)
	{
		await approvals.RejectAsync(id, request.Reason, cancellationToken);
		return NoContent();
	}

	[HttpPost("approve")]
	[HasPermission(QuorumPermissions.Horas.Aprobar)]
	public async Task<ActionResult<BatchDecisionResult>> ApproveBatch([FromBody] BatchDecisionRequest request, CancellationToken cancellationToken) =>
		Ok(await approvals.ApproveBatchAsync(request.Ids, cancellationToken));

	[HttpPost("reject")]
	[HasPermission(QuorumPermissions.Horas.Aprobar)]
	public async Task<ActionResult<BatchDecisionResult>> RejectBatch([FromBody] BatchDecisionRequest request, CancellationToken cancellationToken) =>
		Ok(await approvals.RejectBatchAsync(request.Ids, request.Reason ?? string.Empty, cancellationToken));
}
