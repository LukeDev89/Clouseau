using Quorum.Contracts.Comun;
using Refit;

namespace Quorum.Contracts.Proyectos;

/// <summary>
/// API del módulo Proyectos (rutas bajo /api/proyectos): projects, assignments, hours summary and team occupancy.
/// </summary>
[QuorumApi]
public interface IProyectosApi
{
	[Get("/api/proyectos")]
	Task<PagedResult<ProjectListItemDto>> ListAsync([Query] ProjectQuery query, CancellationToken cancellationToken = default);

	[Get("/api/proyectos/{id}")]
	Task<ProjectDto> GetAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/proyectos")]
	Task<ProjectDto> CreateAsync([Body] SaveProjectRequest request, CancellationToken cancellationToken = default);

	[Put("/api/proyectos/{id}")]
	Task<ProjectDto> UpdateAsync(Guid id, [Body] SaveProjectRequest request, CancellationToken cancellationToken = default);

	[Delete("/api/proyectos/{id}")]
	Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);

	[Get("/api/proyectos/{id}/assignments")]
	Task<IReadOnlyList<AssignmentDto>> AssignmentsAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/proyectos/{id}/assignments")]
	Task<AssignmentDto> AddAssignmentAsync(Guid id, [Body] SaveAssignmentRequest request, CancellationToken cancellationToken = default);

	[Put("/api/proyectos/{id}/assignments/{assignmentId}")]
	Task<AssignmentDto> UpdateAssignmentAsync(Guid id, Guid assignmentId, [Body] SaveAssignmentRequest request, CancellationToken cancellationToken = default);

	[Delete("/api/proyectos/{id}/assignments/{assignmentId}")]
	Task DeleteAssignmentAsync(Guid id, Guid assignmentId, CancellationToken cancellationToken = default);

	[Get("/api/proyectos/{id}/hours-summary")]
	Task<ProjectHoursSummaryDto> HoursSummaryAsync(Guid id, CancellationToken cancellationToken = default);

	/// <summary>Occupancy of the people the current user sees (capacity vs planned vs loaded) for a month.</summary>
	[Get("/api/proyectos/occupancy")]
	Task<TeamOccupancyDto> OccupancyAsync([Query] int year, [Query] int month, CancellationToken cancellationToken = default);
}
