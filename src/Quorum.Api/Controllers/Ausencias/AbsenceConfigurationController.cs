using Quorum.Contracts.Ausencias;
using Quorum.Contracts.Comun;
using Quorum.Services.Ausencias;

namespace Quorum.Api.Controllers.Ausencias;

/// <summary>Configuration > Absence types and balances.</summary>
[Route("api/absences")]
[HasPermission(QuorumPermissions.Ausencias.Configurar)]
public sealed class AbsenceConfigurationController(IAbsenceConfigurationService configuration) : QuorumControllerBase
{
	[HttpPost("types")]
	public async Task<ActionResult<AbsenceTypeDto>> CreateType([FromBody] AbsenceTypeDto request, CancellationToken cancellationToken) =>
		Ok(await configuration.CreateTypeAsync(request, cancellationToken));

	[HttpPut("types/{id:guid}")]
	public async Task<ActionResult<AbsenceTypeDto>> UpdateType(Guid id, [FromBody] AbsenceTypeDto request, CancellationToken cancellationToken) =>
		Ok(await configuration.UpdateTypeAsync(id, request, cancellationToken));

	[HttpDelete("types/{id:guid}")]
	public async Task<IActionResult> DeleteType(Guid id, CancellationToken cancellationToken)
	{
		await configuration.DeleteTypeAsync(id, cancellationToken);
		return NoContent();
	}

	[HttpGet("balances")]
	public async Task<ActionResult<PagedResult<AbsenceBalanceRowDto>>> Balances([FromQuery] AbsenceBalanceQuery query, CancellationToken cancellationToken) =>
		Ok(await configuration.BalancesAsync(query, cancellationToken));

	[HttpPost("balances/bulk")]
	public async Task<ActionResult<BulkOperationResultDto>> Bulk([FromBody] BulkAllowanceRequest request, CancellationToken cancellationToken) =>
		Ok(await configuration.BulkAllowanceAsync(request, cancellationToken));

	[HttpPost("balances/carry-over")]
	public async Task<ActionResult<BulkOperationResultDto>> CarryOver([FromBody] CarryOverRequest request, CancellationToken cancellationToken) =>
		Ok(await configuration.CarryOverAsync(request, cancellationToken));

	[HttpPost("balances/adjust")]
	public async Task<ActionResult<AbsenceBalanceRowDto>> Adjust([FromBody] BalanceAdjustmentRequest request, CancellationToken cancellationToken) =>
		Ok(await configuration.AdjustAsync(request, cancellationToken));

	[HttpGet("balances/adjustments")]
	public async Task<ActionResult<IReadOnlyList<BalanceAdjustmentDto>>> Adjustments([FromQuery] Guid personId, [FromQuery] Guid absenceTypeId, [FromQuery] int year, CancellationToken cancellationToken) =>
		Ok(await configuration.AdjustmentsAsync(personId, absenceTypeId, year, cancellationToken));
}
