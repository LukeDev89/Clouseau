using Microsoft.AspNetCore.Authorization;
using Quorum.Api.Controllers.Feedback;
using Quorum.Contracts.Comun;
using Quorum.Contracts.Incidencias;
using Quorum.Services.Incidencias;

namespace Quorum.Api.Controllers.Incidencias;

/// <summary>
/// HR incidents (routes under /api/incidencias). Reporting needs Incidencias.Reportar; managing (edit, states) Incidencias.Gestionar. Who sees
/// what (confidential ones only HR and the reporter) is applied by the service.
/// </summary>
[Route("api/incidencias")]
[Authorize]
[HasAnyPermission(QuorumPermissions.Incidencias.Reportar, QuorumPermissions.Incidencias.Gestionar)]
public sealed class IncidenciasController(IIncidentService incidents) : QuorumControllerBase
{
	[HttpGet("incidents")]
	public async Task<ActionResult<PagedResult<IncidentListItemDto>>> List([FromQuery] IncidentQuery query, CancellationToken cancellationToken) =>
		Ok(await incidents.ListAsync(query, cancellationToken));

	[HttpGet("incidents/{id:guid}")]
	public async Task<ActionResult<IncidentDto>> Get(Guid id, CancellationToken cancellationToken) => Ok(await incidents.GetAsync(id, cancellationToken));

	[HttpPost("incidents")]
	public async Task<ActionResult<IncidentDto>> Create([FromBody] SaveIncidentRequest request, CancellationToken cancellationToken)
	{
		var created = await incidents.CreateAsync(request, cancellationToken);
		return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
	}

	[HttpPut("incidents/{id:guid}")]
	[HasPermission(QuorumPermissions.Incidencias.Gestionar)]
	public async Task<ActionResult<IncidentDto>> Update(Guid id, [FromBody] SaveIncidentRequest request, CancellationToken cancellationToken) =>
		Ok(await incidents.UpdateAsync(id, request, cancellationToken));

	[HttpPost("incidents/{id:guid}/state")]
	[HasPermission(QuorumPermissions.Incidencias.Gestionar)]
	public async Task<ActionResult<IncidentDto>> ChangeState(Guid id, [FromBody] ChangeIncidentStateRequest request, CancellationToken cancellationToken) =>
		Ok(await incidents.ChangeStateAsync(id, request, cancellationToken));

	[HttpPost("incidents/{id:guid}/notes")]
	public async Task<ActionResult<IncidentNoteDto>> AddNote(Guid id, [FromBody] AddIncidentNoteRequest request, CancellationToken cancellationToken) =>
		Ok(await incidents.AddNoteAsync(id, request, cancellationToken));

	[HttpGet("summary")]
	public async Task<ActionResult<IncidentSummaryDto>> Summary(CancellationToken cancellationToken) => Ok(await incidents.SummaryAsync(cancellationToken));

	[HttpGet("categories")]
	public async Task<ActionResult<IReadOnlyList<string>>> Categories(CancellationToken cancellationToken) => Ok(await incidents.CategoriesAsync(cancellationToken));

	[HttpGet("people")]
	public async Task<ActionResult<IReadOnlyList<LookupItem>>> People([FromQuery] string? search, CancellationToken cancellationToken) =>
		Ok(await incidents.PeopleAsync(search, cancellationToken));
}
