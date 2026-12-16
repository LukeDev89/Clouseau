using Quorum.Contracts.Comun;
using Refit;

namespace Quorum.Contracts.Incidencias;

/// <summary>HR incidents API (routes under /api/incidencias).</summary>
[QuorumApi]
public interface IIncidenciasApi
{
	[Get("/api/incidencias/incidents")]
	Task<PagedResult<IncidentListItemDto>> ListAsync([Query] IncidentQuery query, CancellationToken cancellationToken = default);

	[Get("/api/incidencias/incidents/{id}")]
	Task<IncidentDto> GetAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/incidencias/incidents")]
	Task<IncidentDto> CreateAsync([Body] SaveIncidentRequest request, CancellationToken cancellationToken = default);

	[Put("/api/incidencias/incidents/{id}")]
	Task<IncidentDto> UpdateAsync(Guid id, [Body] SaveIncidentRequest request, CancellationToken cancellationToken = default);

	[Post("/api/incidencias/incidents/{id}/state")]
	Task<IncidentDto> ChangeStateAsync(Guid id, [Body] ChangeIncidentStateRequest request, CancellationToken cancellationToken = default);

	[Post("/api/incidencias/incidents/{id}/notes")]
	Task<IncidentNoteDto> AddNoteAsync(Guid id, [Body] AddIncidentNoteRequest request, CancellationToken cancellationToken = default);

	[Get("/api/incidencias/summary")]
	Task<IncidentSummaryDto> SummaryAsync(CancellationToken cancellationToken = default);

	[Get("/api/incidencias/categories")]
	Task<IReadOnlyList<string>> CategoriesAsync(CancellationToken cancellationToken = default);

	/// <summary>Active people that can be the subject of a report (anyone in the company, not only the user's team).</summary>
	[Get("/api/incidencias/people")]
	Task<IReadOnlyList<LookupItem>> PeopleAsync([Query] string? search = null, CancellationToken cancellationToken = default);
}
