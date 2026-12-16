using Microsoft.AspNetCore.Authorization;
using Quorum.Contracts.Ausencias;
using Quorum.Services.Ausencias;

namespace Quorum.Api.Controllers.Ausencias;

/// <summary>Holidays: any user reads them (calendars); editing and importing requires Ausencias.Configurar.</summary>
[Route("api/absences/holidays")]
public sealed class HolidaysController(IHolidayService holidays) : QuorumControllerBase
{
	[HttpGet]
	[Authorize]
	public async Task<ActionResult<IReadOnlyList<HolidayDto>>> List([FromQuery] int year, [FromQuery] string? province, CancellationToken cancellationToken) =>
		Ok(await holidays.ListAsync(year is >= 2000 and <= 2100 ? year : DateTime.UtcNow.Year, province, cancellationToken));

	[HttpGet("importable-years")]
	[Authorize]
	public ActionResult<IReadOnlyList<int>> ImportableYears() => Ok(ArgentineHolidays.Years);

	[HttpPost]
	[HasPermission(QuorumPermissions.Ausencias.Configurar)]
	public async Task<ActionResult<HolidayDto>> Create([FromBody] HolidayDto request, CancellationToken cancellationToken) =>
		Ok(await holidays.CreateAsync(request, cancellationToken));

	[HttpPut("{id:guid}")]
	[HasPermission(QuorumPermissions.Ausencias.Configurar)]
	public async Task<ActionResult<HolidayDto>> Update(Guid id, [FromBody] HolidayDto request, CancellationToken cancellationToken) =>
		Ok(await holidays.UpdateAsync(id, request, cancellationToken));

	[HttpDelete("{id:guid}")]
	[HasPermission(QuorumPermissions.Ausencias.Configurar)]
	public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
	{
		await holidays.DeleteAsync(id, cancellationToken);
		return NoContent();
	}

	[HttpPost("import/{year:int}")]
	[HasPermission(QuorumPermissions.Ausencias.Configurar)]
	public async Task<ActionResult<HolidayImportResultDto>> Import(int year, CancellationToken cancellationToken) =>
		Ok(await holidays.ImportAsync(year, cancellationToken));
}
