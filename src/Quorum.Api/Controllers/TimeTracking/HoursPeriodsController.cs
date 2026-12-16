using Quorum.Contracts.TimeTracking;
using Quorum.Services.TimeTracking;

namespace Quorum.Api.Controllers.TimeTracking;

/// <summary>Monthly close of hours.</summary>
[Route("api/hours/periods")]
[HasPermission(QuorumPermissions.TimeTracking.ClosePeriod)]
public sealed class HoursPeriodsController(IPeriodCloseService periods) : QuorumControllerBase
{
	[HttpGet]
	public async Task<ActionResult<IReadOnlyList<PeriodDto>>> List([FromQuery] int year, CancellationToken cancellationToken) =>
		Ok(await periods.ListAsync(year, cancellationToken));

	[HttpGet("{year:int}/{month:int}")]
	public async Task<ActionResult<PeriodSummaryDto>> Get(int year, int month, CancellationToken cancellationToken) =>
		Ok(await periods.GetAsync(year, month, cancellationToken));

	[HttpPost("{year:int}/{month:int}/close")]
	public async Task<ActionResult<PeriodDto>> Close(int year, int month, CancellationToken cancellationToken) =>
		Ok(await periods.CloseAsync(year, month, cancellationToken));

	[HttpPost("{year:int}/{month:int}/reopen")]
	public async Task<ActionResult<PeriodDto>> Reopen(int year, int month, CancellationToken cancellationToken) =>
		Ok(await periods.ReopenAsync(year, month, cancellationToken));
}

/// <summary>CSV import of hours with preview.</summary>
[Route("api/hours/import")]
[HasPermission(QuorumPermissions.TimeTracking.Import)]
public sealed class HoursImportController(IHoursImportService import) : QuorumControllerBase
{
	[HttpPost("preview")]
	[RequestSizeLimit(8_000_000)]
	public async Task<ActionResult<ImportResultDto>> Preview([FromBody] ImportHoursRequest request, CancellationToken cancellationToken) =>
		Ok(await import.PreviewAsync(request.Content, cancellationToken));

	[HttpPost]
	[RequestSizeLimit(8_000_000)]
	public async Task<ActionResult<ImportResultDto>> Import([FromBody] ImportHoursRequest request, CancellationToken cancellationToken) =>
		Ok(await import.ImportAsync(request.Content, cancellationToken));
}
