using Quorum.Contracts.Comun;
using Refit;

namespace Quorum.Contracts.Tableros;

/// <summary>
/// Boards module API (routes under /api/boards): connections to Azure DevOps and Jira, project links, sync, activity types, internal tasks and
/// "My tasks" for the timesheet.
/// </summary>
[QuorumApi]
public interface ITablerosApi
{
	// Connections (Tableros.Configurar; reading them and syncing also with Tableros.Sincronizar).

	[Get("/api/boards/connections")]
	Task<IReadOnlyList<BoardConnectionDto>> ListConnectionsAsync(CancellationToken cancellationToken = default);

	[Get("/api/boards/connections/{id}")]
	Task<BoardConnectionDto> GetConnectionAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/boards/connections")]
	Task<BoardConnectionDto> CreateConnectionAsync([Body] SaveBoardConnectionRequest request, CancellationToken cancellationToken = default);

	[Put("/api/boards/connections/{id}")]
	Task<BoardConnectionDto> UpdateConnectionAsync(Guid id, [Body] SaveBoardConnectionRequest request, CancellationToken cancellationToken = default);

	[Delete("/api/boards/connections/{id}")]
	Task DeleteConnectionAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/boards/connections/test")]
	Task<BoardTestResultDto> TestConnectionAsync([Body] TestBoardConnectionRequest request, CancellationToken cancellationToken = default);

	[Post("/api/boards/connections/{id}/sync")]
	Task<SyncRunDto> SyncNowAsync(Guid id, CancellationToken cancellationToken = default);

	[Get("/api/boards/connections/{id}/runs")]
	Task<PagedResult<SyncRunDto>> ListRunsAsync(Guid id, [Query] PageQuery query, CancellationToken cancellationToken = default);

	[Get("/api/boards/connections/{id}/remote-projects")]
	Task<IReadOnlyList<RemoteProjectDto>> ListRemoteProjectsAsync(Guid id, CancellationToken cancellationToken = default);

	// Links between Quorum projects and external projects (Tableros.Configurar).

	[Get("/api/boards/connections/{id}/links")]
	Task<IReadOnlyList<ProjectBoardLinkDto>> ListLinksAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/boards/connections/{id}/links")]
	Task<ProjectBoardLinkDto> CreateLinkAsync(Guid id, [Body] SaveProjectBoardLinkRequest request, CancellationToken cancellationToken = default);

	[Put("/api/boards/links/{linkId}")]
	Task<ProjectBoardLinkDto> UpdateLinkAsync(Guid linkId, [Body] SaveProjectBoardLinkRequest request, CancellationToken cancellationToken = default);

	[Delete("/api/boards/links/{linkId}")]
	Task DeleteLinkAsync(Guid linkId, CancellationToken cancellationToken = default);

	// Activity types (any user reads them; Sistema.Configuracion edits them).

	[Get("/api/boards/activity-types")]
	Task<IReadOnlyList<ActivityTypeDto>> ListActivityTypesAsync([Query] bool includeInactive = false, CancellationToken cancellationToken = default);

	[Post("/api/boards/activity-types")]
	Task<ActivityTypeDto> CreateActivityTypeAsync([Body] SaveActivityTypeRequest request, CancellationToken cancellationToken = default);

	[Put("/api/boards/activity-types/{id}")]
	Task<ActivityTypeDto> UpdateActivityTypeAsync(Guid id, [Body] SaveActivityTypeRequest request, CancellationToken cancellationToken = default);

	[Delete("/api/boards/activity-types/{id}")]
	Task DeleteActivityTypeAsync(Guid id, CancellationToken cancellationToken = default);

	// Internal tasks of a project (Proyectos.Editar on projects the user manages, or Tableros.Configurar).

	[Get("/api/boards/projects/{projectId}/internal-tasks")]
	Task<PagedResult<WorkItemDto>> ListInternalTasksAsync(Guid projectId, [Query] InternalTaskQuery query, CancellationToken cancellationToken = default);

	[Post("/api/boards/projects/{projectId}/internal-tasks")]
	Task<WorkItemDto> CreateInternalTaskAsync(Guid projectId, [Body] SaveInternalTaskRequest request, CancellationToken cancellationToken = default);

	[Put("/api/boards/internal-tasks/{id}")]
	Task<WorkItemDto> UpdateInternalTaskAsync(Guid id, [Body] SaveInternalTaskRequest request, CancellationToken cancellationToken = default);

	[Delete("/api/boards/internal-tasks/{id}")]
	Task DeleteInternalTaskAsync(Guid id, CancellationToken cancellationToken = default);

	// My tasks (Horas.Cargar): active items assigned to the current person, current sprint first, with search.

	[Get("/api/boards/my-tasks")]
	Task<PagedResult<MyTaskDto>> MyTasksAsync([Query] MyTasksQuery query, CancellationToken cancellationToken = default);
}
