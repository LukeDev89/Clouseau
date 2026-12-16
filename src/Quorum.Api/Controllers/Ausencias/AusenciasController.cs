using Microsoft.AspNetCore.Authorization;
using Quorum.Contracts.Ausencias;
using Quorum.Contracts.Comun;
using Quorum.Services.Ausencias;

namespace Quorum.Api.Controllers.Ausencias;

/// <summary>
/// Absences: own requests and balances (Ausencias.Solicitar), approvals (Ausencias.Aprobar, visibility applied in the service), team calendar
/// and attachments (owner, approvers, HR).
/// </summary>
[Route("api/absences")]
[Authorize]
public sealed class AusenciasController(IAbsenceRequestService requests, ITeamCalendarService calendar) : QuorumControllerBase
{
	[HttpGet("types")]
	public async Task<ActionResult<IReadOnlyList<AbsenceTypeDto>>> Types([FromQuery] bool includeInactive = false, CancellationToken cancellationToken = default) =>
		Ok(await requests.TypesAsync(includeInactive, cancellationToken));

	[HttpGet("me/balances")]
	[HasPermission(QuorumPermissions.Ausencias.Solicitar)]
	public async Task<ActionResult<IReadOnlyList<AbsenceBalanceSummaryDto>>> MyBalances([FromQuery] DateOnly? date, CancellationToken cancellationToken) =>
		Ok(await requests.MyBalancesAsync(date, cancellationToken));

	[HttpGet("me/requests")]
	[HasPermission(QuorumPermissions.Ausencias.Solicitar)]
	public async Task<ActionResult<PagedResult<AbsenceRequestDto>>> MyRequests([FromQuery] AbsenceRequestQuery query, CancellationToken cancellationToken) =>
		Ok(await requests.MyRequestsAsync(query, cancellationToken));

	[HttpGet("me/summary")]
	public async Task<ActionResult<AbsenceHomeSummaryDto>> HomeSummary(CancellationToken cancellationToken) =>
		Ok(await requests.HomeSummaryAsync(cancellationToken));

	[HttpPost("preview")]
	[HasPermission(QuorumPermissions.Ausencias.Solicitar)]
	public async Task<ActionResult<AbsencePreviewDto>> Preview([FromBody] AbsencePreviewRequest request, CancellationToken cancellationToken) =>
		Ok(await requests.PreviewAsync(request, cancellationToken));

	[HttpPost("requests")]
	[HasPermission(QuorumPermissions.Ausencias.Solicitar)]
	public async Task<ActionResult<AbsenceRequestDto>> Create([FromBody] CreateAbsenceRequest request, CancellationToken cancellationToken) =>
		Ok(await requests.CreateAsync(request, cancellationToken));

	[HttpPost("requests/{id:guid}/cancel")]
	[HasPermission(QuorumPermissions.Ausencias.Solicitar)]
	public async Task<ActionResult<AbsenceRequestDto>> Cancel(Guid id, CancellationToken cancellationToken) =>
		Ok(await requests.CancelAsync(id, cancellationToken));

	[HttpPost("attachments")]
	[HasPermission(QuorumPermissions.Ausencias.Solicitar)]
	[RequestSizeLimit(6 * 1024 * 1024)]
	[RequestFormLimits(MultipartBodyLengthLimit = 6 * 1024 * 1024)]
	public async Task<ActionResult<UploadedFileDto>> Upload(IFormFile file, CancellationToken cancellationToken)
	{
		await using var stream = file.OpenReadStream();
		return Ok(await requests.UploadAttachmentAsync(stream, file.FileName, file.ContentType, file.Length, cancellationToken));
	}

	[HttpGet("requests/{id:guid}/attachment")]
	[Produces("application/octet-stream", "application/json")]
	public async Task<IActionResult> Attachment(Guid id, CancellationToken cancellationToken)
	{
		var file = await requests.GetAttachmentAsync(id, cancellationToken);
		return File(file.Content ?? [], file.ContentType, file.Name);
	}

	[HttpGet("approvals")]
	[HasPermission(QuorumPermissions.Ausencias.Aprobar)]
	public async Task<ActionResult<PagedResult<AbsenceApprovalItemDto>>> Approvals([FromQuery] AbsenceApprovalQuery query, CancellationToken cancellationToken) =>
		Ok(await requests.ApprovalsAsync(query, cancellationToken));

	[HttpPost("approvals/decide")]
	[HasPermission(QuorumPermissions.Ausencias.Aprobar)]
	public async Task<ActionResult<AbsenceDecisionResultDto>> Decide([FromBody] DecideAbsencesRequest request, CancellationToken cancellationToken) =>
		Ok(await requests.DecideAsync(request, cancellationToken));

	[HttpGet("calendar")]
	public async Task<ActionResult<TeamCalendarDto>> Calendar([FromQuery] int year, [FromQuery] int month, [FromQuery] Guid? teamId, CancellationToken cancellationToken) =>
		Ok(await calendar.GetAsync(year, month, teamId, cancellationToken));
}
