using Quorum.Contracts.Common;
using Refit;

namespace Quorum.Contracts.Incidents;

/// <summary>HR incidents API (routes under /api/incidents).</summary>
[QuorumApi]
public interface IIncidentsApi
{
	[Get("/api/incidents/incidents")]
	Task<PagedResult<IncidentListItemDto>> ListAsync([Query] IncidentQuery query, CancellationToken cancellationToken = default);

	[Get("/api/incidents/incidents/{id}")]
	Task<IncidentDto> GetAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/incidents/incidents")]
	Task<IncidentDto> CreateAsync([Body] SaveIncidentRequest request, CancellationToken cancellationToken = default);

	[Put("/api/incidents/incidents/{id}")]
	Task<IncidentDto> UpdateAsync(Guid id, [Body] SaveIncidentRequest request, CancellationToken cancellationToken = default);

	[Post("/api/incidents/incidents/{id}/state")]
	Task<IncidentDto> ChangeStateAsync(Guid id, [Body] ChangeIncidentStateRequest request, CancellationToken cancellationToken = default);

	[Post("/api/incidents/incidents/{id}/notes")]
	Task<IncidentNoteDto> AddNoteAsync(Guid id, [Body] AddIncidentNoteRequest request, CancellationToken cancellationToken = default);

	[Get("/api/incidents/summary")]
	Task<IncidentSummaryDto> SummaryAsync(CancellationToken cancellationToken = default);

	[Get("/api/incidents/categories")]
	Task<IReadOnlyList<string>> CategoriesAsync(CancellationToken cancellationToken = default);

	/// <summary>Active people that can be the subject of a report (anyone in the company, not only the user's team).</summary>
	[Get("/api/incidents/people")]
	Task<IReadOnlyList<LookupItem>> PeopleAsync([Query] string? search = null, CancellationToken cancellationToken = default);
}
