using Quorum.Contracts.Common;
using Refit;

namespace Quorum.Contracts.Projects;

/// <summary>
/// API of the Projects module (routes under /api/projects): projects, assignments, hours summary and team occupancy.
/// </summary>
[QuorumApi]
public interface IProjectsApi
{
	[Get("/api/projects")]
	Task<PagedResult<ProjectListItemDto>> ListAsync([Query] ProjectQuery query, CancellationToken cancellationToken = default);

	[Get("/api/projects/{id}")]
	Task<ProjectDto> GetAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/projects")]
	Task<ProjectDto> CreateAsync([Body] SaveProjectRequest request, CancellationToken cancellationToken = default);

	[Put("/api/projects/{id}")]
	Task<ProjectDto> UpdateAsync(Guid id, [Body] SaveProjectRequest request, CancellationToken cancellationToken = default);

	[Delete("/api/projects/{id}")]
	Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);

	[Get("/api/projects/{id}/assignments")]
	Task<IReadOnlyList<AssignmentDto>> AssignmentsAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/projects/{id}/assignments")]
	Task<AssignmentDto> AddAssignmentAsync(Guid id, [Body] SaveAssignmentRequest request, CancellationToken cancellationToken = default);

	[Put("/api/projects/{id}/assignments/{assignmentId}")]
	Task<AssignmentDto> UpdateAssignmentAsync(Guid id, Guid assignmentId, [Body] SaveAssignmentRequest request, CancellationToken cancellationToken = default);

	[Delete("/api/projects/{id}/assignments/{assignmentId}")]
	Task DeleteAssignmentAsync(Guid id, Guid assignmentId, CancellationToken cancellationToken = default);

	[Get("/api/projects/{id}/hours-summary")]
	Task<ProjectHoursSummaryDto> HoursSummaryAsync(Guid id, CancellationToken cancellationToken = default);

	/// <summary>Occupancy of the people the current user sees (capacity vs planned vs loaded) for a month.</summary>
	[Get("/api/projects/occupancy")]
	Task<TeamOccupancyDto> OccupancyAsync([Query] int year, [Query] int month, CancellationToken cancellationToken = default);
}
