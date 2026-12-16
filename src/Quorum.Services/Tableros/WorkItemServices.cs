using System.Linq.Expressions;
using Quorum.Contracts.Comun;
using Quorum.Contracts.Errores;
using Quorum.Contracts.Tableros;
using Quorum.Model.Horas;
using Quorum.Model.Personas;
using Quorum.Model.Proyectos;
using Quorum.Model.Sistema;
using Quorum.Model.Tableros;
using Quorum.Services.Seguridad;

namespace Quorum.Services.Tableros;

/// <summary>Configuración &gt; Tipos de actividad.</summary>
public interface IActivityTypeService
{
	Task<IReadOnlyList<ActivityTypeDto>> ListAsync(bool includeInactive, CancellationToken cancellationToken = default);
	Task<ActivityTypeDto> CreateAsync(SaveActivityTypeRequest request, CancellationToken cancellationToken = default);
	Task<ActivityTypeDto> UpdateAsync(Guid id, SaveActivityTypeRequest request, CancellationToken cancellationToken = default);
	Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}

public sealed class ActivityTypeService(QuorumDbContext db, IAuditLogger audit) : IActivityTypeService
{
	public async Task<IReadOnlyList<ActivityTypeDto>> ListAsync(bool includeInactive, CancellationToken cancellationToken = default) =>
		await Project(db.Set<ActivityType>().Where(a => includeInactive || a.IsActive).OrderBy(a => a.Name)).ToListAsync(cancellationToken);

	public async Task<ActivityTypeDto> CreateAsync(SaveActivityTypeRequest request, CancellationToken cancellationToken = default)
	{
		await EnsureUniqueAsync(request.Name, null, cancellationToken);
		var type = new ActivityType();
		Apply(type, request);
		db.Add(type);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync("Boards.ActivityTypeCreated", nameof(ActivityType), type.Id.ToString(), new { type.Name }, cancellationToken);
		return await Project(db.Set<ActivityType>().Where(a => a.Id == type.Id)).FirstAsync(cancellationToken);
	}

	public async Task<ActivityTypeDto> UpdateAsync(Guid id, SaveActivityTypeRequest request, CancellationToken cancellationToken = default)
	{
		var type = await db.Set<ActivityType>().FirstOrDefaultAsync(a => a.Id == id, cancellationToken) ?? throw new NotFoundException();
		await EnsureUniqueAsync(request.Name, id, cancellationToken);
		Apply(type, request);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync("Boards.ActivityTypeUpdated", nameof(ActivityType), type.Id.ToString(), new { type.Name, type.IsActive }, cancellationToken);
		return await Project(db.Set<ActivityType>().Where(a => a.Id == type.Id)).FirstAsync(cancellationToken);
	}

	public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
	{
		var type = await db.Set<ActivityType>().FirstOrDefaultAsync(a => a.Id == id, cancellationToken) ?? throw new NotFoundException();
		if (await db.Set<TimeEntry>().AnyAsync(e => e.ActivityTypeId == id, cancellationToken) || await db.Set<RunningTimer>().AnyAsync(t => t.ActivityTypeId == id, cancellationToken))
			throw new QuorumException(ErrorCodes.Boards.ActivityTypeInUse, "El tipo de actividad tiene horas cargadas: desactivalo en lugar de eliminarlo.", 409);
		db.Remove(type);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync("Boards.ActivityTypeDeleted", nameof(ActivityType), id.ToString(), new { type.Name }, cancellationToken);
	}

	private IQueryable<ActivityTypeDto> Project(IQueryable<ActivityType> types) => types.AsNoTracking().Select(a => new ActivityTypeDto(
		a.Id, a.Name, a.RequiresComment, a.IsBillableDefault, a.IsActive, a.Color, db.Set<TimeEntry>().Count(e => e.ActivityTypeId == a.Id)));

	private static void Apply(ActivityType type, SaveActivityTypeRequest request)
	{
		type.Name = request.Name.Trim();
		type.RequiresComment = request.RequiresComment;
		type.IsBillableDefault = request.IsBillableDefault;
		type.IsActive = request.IsActive;
		type.Color = string.IsNullOrWhiteSpace(request.Color) ? null : request.Color.Trim();
	}

	private async Task EnsureUniqueAsync(string name, Guid? exceptId, CancellationToken cancellationToken)
	{
		var normalized = name.Trim().ToLower();
		if (await db.Set<ActivityType>().AnyAsync(a => a.Name.ToLower() == normalized && a.Id != exceptId, cancellationToken))
			throw new QuorumException(ErrorCodes.Boards.ActivityTypeNameTaken, "Ya existe un tipo de actividad con ese nombre.", 409);
	}
}

/// <summary>Internal tasks of a project (WorkItem with Source = Internal).</summary>
public interface IInternalTaskService
{
	/// <param name="manageAll">The user has Tableros.Configurar: manages tasks of every project. Otherwise only projects he manages.</param>
	Task<PagedResult<WorkItemDto>> ListAsync(Guid projectId, InternalTaskQuery query, bool manageAll, CancellationToken cancellationToken = default);
	Task<WorkItemDto> CreateAsync(Guid projectId, SaveInternalTaskRequest request, bool manageAll, CancellationToken cancellationToken = default);
	Task<WorkItemDto> UpdateAsync(Guid id, SaveInternalTaskRequest request, bool manageAll, CancellationToken cancellationToken = default);
	Task DeleteAsync(Guid id, bool manageAll, CancellationToken cancellationToken = default);
}

public sealed class InternalTaskService(QuorumDbContext db, ICurrentUser currentUser, IVisibilityService visibility, IAuditLogger audit, TimeProvider clock)
	: IInternalTaskService
{
	public async Task<PagedResult<WorkItemDto>> ListAsync(Guid projectId, InternalTaskQuery query, bool manageAll, CancellationToken cancellationToken = default)
	{
		await EnsureCanManageAsync(projectId, manageAll, cancellationToken);
		var items = db.Set<WorkItem>().AsNoTracking().Where(w => w.ProjectId == projectId && w.Source == WorkItemSource.Internal);
		if (query.Active is { } active)
			items = items.Where(w => w.IsActive == active);
		if (PagingExtensions.LikePattern(query.Search) is { } like)
			items = items.Where(w => EF.Functions.ILike(w.Title, like) || (w.Description != null && EF.Functions.ILike(w.Description, like)));
		items = query.Sort switch
		{
			"Title" => query.Desc ? items.OrderByDescending(w => w.Title) : items.OrderBy(w => w.Title),
			"StateCategory" => query.Desc ? items.OrderByDescending(w => w.StateCategory) : items.OrderBy(w => w.StateCategory),
			_ => items.OrderByDescending(w => w.IsActive).ThenBy(w => w.StateCategory).ThenBy(w => w.Title),
		};
		return await items.Select(WorkItemProjection.ToDto).ToPagedResultAsync(query, cancellationToken);
	}

	public async Task<WorkItemDto> CreateAsync(Guid projectId, SaveInternalTaskRequest request, bool manageAll, CancellationToken cancellationToken = default)
	{
		await EnsureCanManageAsync(projectId, manageAll, cancellationToken);
		var item = new WorkItem { ProjectId = projectId, Source = WorkItemSource.Internal };
		await ApplyAsync(item, request, cancellationToken);
		db.Add(item);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync("Boards.InternalTaskCreated", nameof(WorkItem), item.Id.ToString(), new { item.ProjectId, item.Title }, cancellationToken);
		return await db.Set<WorkItem>().AsNoTracking().Where(w => w.Id == item.Id).Select(WorkItemProjection.ToDto).FirstAsync(cancellationToken);
	}

	public async Task<WorkItemDto> UpdateAsync(Guid id, SaveInternalTaskRequest request, bool manageAll, CancellationToken cancellationToken = default)
	{
		var item = await LoadInternalAsync(id, cancellationToken);
		await EnsureCanManageAsync(item.ProjectId, manageAll, cancellationToken);
		await ApplyAsync(item, request, cancellationToken);
		await db.SaveChangesAsync(cancellationToken);
		return await db.Set<WorkItem>().AsNoTracking().Where(w => w.Id == item.Id).Select(WorkItemProjection.ToDto).FirstAsync(cancellationToken);
	}

	public async Task DeleteAsync(Guid id, bool manageAll, CancellationToken cancellationToken = default)
	{
		var item = await LoadInternalAsync(id, cancellationToken);
		await EnsureCanManageAsync(item.ProjectId, manageAll, cancellationToken);
		if (await db.Set<TimeEntry>().AnyAsync(e => e.WorkItemId == id, cancellationToken) || await db.Set<RunningTimer>().AnyAsync(t => t.WorkItemId == id, cancellationToken))
			throw new QuorumException(ErrorCodes.Boards.TaskHasHours, "La tarea tiene horas cargadas: desactivala en lugar de eliminarla.", 409);
		db.Remove(item);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync("Boards.InternalTaskDeleted", nameof(WorkItem), id.ToString(), new { item.ProjectId, item.Title }, cancellationToken);
	}

	private async Task<WorkItem> LoadInternalAsync(Guid id, CancellationToken cancellationToken)
	{
		var item = await db.Set<WorkItem>().FirstOrDefaultAsync(w => w.Id == id, cancellationToken) ?? throw new NotFoundException();
		if (item.Source != WorkItemSource.Internal)
			throw new QuorumException(ErrorCodes.Boards.NotInternalTask, "Las tareas de un tablero externo se editan en el tablero.", 409);
		return item;
	}

	private async Task ApplyAsync(WorkItem item, SaveInternalTaskRequest request, CancellationToken cancellationToken)
	{
		var category = Enum.TryParse<StateCategory>(request.StateCategory, ignoreCase: true, out var c) && Enum.IsDefined(c) ? c : StateCategory.ToDo;
		if (request.AssigneePersonId is { } personId && !await db.Set<Person>().AnyAsync(p => p.Id == personId, cancellationToken))
			throw new NotFoundException("No se encontró la persona.");
		item.Title = request.Title.Trim();
		item.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
		item.Type = string.IsNullOrWhiteSpace(request.Type) ? null : request.Type.Trim();
		item.StateCategory = category;
		item.State = category.ToString();
		item.AssigneePersonId = request.AssigneePersonId;
		item.AssigneeName = request.AssigneePersonId is { } id
			? await db.Set<Person>().Where(p => p.Id == id).Select(p => p.FirstName + " " + p.LastName).FirstAsync(cancellationToken)
			: null;
		item.OriginalEstimateHours = request.OriginalEstimateHours;
		item.IsActive = request.IsActive;
		item.ClosedAt = category == StateCategory.Done ? item.ClosedAt ?? clock.GetUtcNow() : null;
	}

	/// <summary>Tableros.Configurar or administrator: any project. Otherwise (Proyectos.Editar) only projects the user manages.</summary>
	private async Task EnsureCanManageAsync(Guid projectId, bool manageAll, CancellationToken cancellationToken)
	{
		var project = await db.Set<Project>().AsNoTracking().Where(p => p.Id == projectId).Select(p => new { p.ManagerPersonId }).FirstOrDefaultAsync(cancellationToken)
			?? throw new NotFoundException("No se encontró el proyecto.");
		if (manageAll || (await visibility.GetScopeAsync(cancellationToken)).All)
			return;
		if (currentUser.PersonId is null || project.ManagerPersonId != currentUser.PersonId)
			throw new ForbiddenException("Solo el gestor del proyecto puede administrar sus tareas internas.");
	}
}

/// <summary>"My tasks": what the current person can load hours on (the only source of the timesheet side panel).</summary>
public interface IMyTasksService
{
	Task<PagedResult<MyTaskDto>> ListAsync(MyTasksQuery query, CancellationToken cancellationToken = default);
}

public sealed class MyTasksService(QuorumDbContext db, ICurrentUser currentUser, TimeProvider clock) : IMyTasksService
{
	public async Task<PagedResult<MyTaskDto>> ListAsync(MyTasksQuery query, CancellationToken cancellationToken = default)
	{
		if (currentUser.PersonId is not { } personId)
			return PagedResult<MyTaskDto>.Empty(query.SafePage, query.SafePageSize);
		var today = await TodayAsync(cancellationToken);

		// Assigned to the person, or internal tasks without assignee of projects where the person is currently assigned.
		var assignedProjects = db.Set<ProjectAssignment>()
			.Where(a => a.PersonId == personId && a.From <= today && (a.To == null || a.To >= today))
			.Select(a => a.ProjectId);
		// Only projects where the person can log hours (internal ones or with a current assignment), the same rule as the timesheet.
		var items = db.Set<WorkItem>().AsNoTracking()
			.Where(w => w.IsActive && w.Project.Status != ProjectStatus.Closed)
			.Where(w => (w.AssigneePersonId == personId && (w.Project.IsInternal || assignedProjects.Contains(w.ProjectId)))
				|| (w.Source == WorkItemSource.Internal && w.AssigneePersonId == null && assignedProjects.Contains(w.ProjectId)));
		if (!query.IncludeDone)
			items = items.Where(w => w.StateCategory != StateCategory.Done);
		if (query.ProjectId is { } projectId)
			items = items.Where(w => w.ProjectId == projectId);
		if (PagingExtensions.LikePattern(query.Search) is { } like)
		{
			items = items.Where(w => EF.Functions.ILike(w.Title, like) || (w.ExternalKey != null && EF.Functions.ILike(w.ExternalKey, like))
				|| EF.Functions.ILike(w.Project.Name, like) || EF.Functions.ILike(w.Project.Code, like));
		}

		return await items
			.OrderByDescending(w => w.SprintStart != null && w.SprintStart <= today && w.SprintEnd != null && w.SprintEnd >= today)
			.ThenBy(w => w.StateCategory == StateCategory.InProgress ? 0 : 1)
			.ThenByDescending(w => w.ExternalChangedAt ?? w.UpdatedAt ?? w.CreatedAt)
			.ThenBy(w => w.Title)
			.Select(w => new MyTaskDto(
				w.Id,
				w.ProjectId,
				w.Project.Code,
				w.Project.Name,
				w.Project.Color,
				w.Source.ToString(),
				w.ExternalKey,
				w.Url,
				w.Title,
				w.Type,
				w.State,
				w.StateCategory.ToString(),
				w.SprintName,
				w.SprintStart,
				w.SprintEnd,
				w.SprintStart != null && w.SprintStart <= today && w.SprintEnd != null && w.SprintEnd >= today,
				w.RemainingHours,
				w.CompletedHours,
				w.OriginalEstimateHours))
			.ToPagedResultAsync(query, cancellationToken);
	}

	/// <summary>Today in the company time zone.</summary>
	private async Task<DateOnly> TodayAsync(CancellationToken cancellationToken)
	{
		var timezone = await db.Set<CompanyProfile>().AsNoTracking().Select(c => c.Timezone).FirstOrDefaultAsync(cancellationToken);
		var now = clock.GetUtcNow();
		try
		{
			if (!string.IsNullOrWhiteSpace(timezone))
				return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, TimeZoneInfo.FindSystemTimeZoneById(timezone)).DateTime);
		}
		catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
		{
			// Unknown zone: UTC.
		}
		return DateOnly.FromDateTime(now.UtcDateTime);
	}
}

internal static class WorkItemProjection
{
	public static readonly Expression<Func<WorkItem, WorkItemDto>> ToDto = w => new WorkItemDto(
		w.Id,
		w.ProjectId,
		w.Project.Code,
		w.Project.Name,
		w.Project.Color,
		w.Source.ToString(),
		w.ExternalKey,
		w.Url,
		w.Title,
		w.Description,
		w.Type,
		w.State,
		w.StateCategory.ToString(),
		w.AssigneePersonId,
		w.AssigneePerson != null ? w.AssigneePerson.FirstName + " " + w.AssigneePerson.LastName : w.AssigneeName,
		w.SprintName,
		w.SprintStart,
		w.SprintEnd,
		w.OriginalEstimateHours,
		w.RemainingHours,
		w.CompletedHours,
		w.StoryPoints,
		w.Priority,
		w.IsActive,
		w.ClosedAt);
}
