using Quorum.Contracts.Errors;
using Quorum.Contracts.Boards;
using Quorum.Model.Projects;
using Quorum.Model.Boards;
using Quorum.Services.Security;

namespace Quorum.Services.Boards;

/// <summary>Links between Quorum projects and external projects of a connection.</summary>
public interface IProjectBoardLinkService
{
	Task<IReadOnlyList<ProjectBoardLinkDto>> ListAsync(Guid connectionId, CancellationToken cancellationToken = default);
	Task<ProjectBoardLinkDto> CreateAsync(Guid connectionId, SaveProjectBoardLinkRequest request, CancellationToken cancellationToken = default);
	Task<ProjectBoardLinkDto> UpdateAsync(Guid linkId, SaveProjectBoardLinkRequest request, CancellationToken cancellationToken = default);
	Task DeleteAsync(Guid linkId, CancellationToken cancellationToken = default);
}

/// <summary>Links of a connection: the user configures the connection (<see cref="IBoardAccess"/>) and the project is one of theirs.</summary>
public sealed class ProjectBoardLinkService(QuorumDbContext db, IBoardAccess access, IAuditLogger audit) : IProjectBoardLinkService
{
	public async Task<IReadOnlyList<ProjectBoardLinkDto>> ListAsync(Guid connectionId, CancellationToken cancellationToken = default)
	{
		await access.EnsureManageableAsync(connectionId, cancellationToken);
		return await Project(db.Set<ProjectBoardLink>().Where(l => l.BoardConnectionId == connectionId).OrderBy(l => l.Project.Code).ThenBy(l => l.ExternalProjectName))
			.ToListAsync(cancellationToken);
	}

	public async Task<ProjectBoardLinkDto> CreateAsync(Guid connectionId, SaveProjectBoardLinkRequest request, CancellationToken cancellationToken = default)
	{
		await access.EnsureManageableAsync(connectionId, cancellationToken);
		await EnsureProjectAsync(request.ProjectId, cancellationToken);
		await EnsureUniqueAsync(connectionId, request, null, cancellationToken);
		var link = new ProjectBoardLink { BoardConnectionId = connectionId };
		Apply(link, request);
		db.Add(link);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync("Boards.LinkCreated", nameof(ProjectBoardLink), link.Id.ToString(), new { link.ProjectId, link.ExternalProjectId, link.Filter }, cancellationToken);
		return await Project(db.Set<ProjectBoardLink>().Where(l => l.Id == link.Id)).FirstAsync(cancellationToken);
	}

	public async Task<ProjectBoardLinkDto> UpdateAsync(Guid linkId, SaveProjectBoardLinkRequest request, CancellationToken cancellationToken = default)
	{
		var link = await db.Set<ProjectBoardLink>().FirstOrDefaultAsync(l => l.Id == linkId, cancellationToken) ?? throw new NotFoundException();
		await access.EnsureManageableAsync(link.BoardConnectionId, cancellationToken);
		await EnsureProjectAsync(request.ProjectId, cancellationToken);
		await EnsureUniqueAsync(link.BoardConnectionId, request, linkId, cancellationToken);
		var scopeChanged = link.ProjectId != request.ProjectId || link.ExternalProjectId != request.ExternalProjectId.Trim();
		if (scopeChanged)
		{
			// Another project or external project: the imported items no longer belong to this link.
			await BoardItemCleanup.DetachItemsAsync(db, w => w.ProjectBoardLinkId == linkId, detachConnection: false, cancellationToken);
		}
		Apply(link, request);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync("Boards.LinkUpdated", nameof(ProjectBoardLink), link.Id.ToString(), new { link.ProjectId, link.ExternalProjectId, link.Filter }, cancellationToken);
		return await Project(db.Set<ProjectBoardLink>().Where(l => l.Id == link.Id)).FirstAsync(cancellationToken);
	}

	public async Task DeleteAsync(Guid linkId, CancellationToken cancellationToken = default)
	{
		var link = await db.Set<ProjectBoardLink>().FirstOrDefaultAsync(l => l.Id == linkId, cancellationToken) ?? throw new NotFoundException();
		await access.EnsureManageableAsync(link.BoardConnectionId, cancellationToken);
		await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
		{
			await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
			await BoardItemCleanup.DetachItemsAsync(db, w => w.ProjectBoardLinkId == linkId, detachConnection: false, cancellationToken);
			await db.Set<ProjectBoardLink>().Where(l => l.Id == linkId).ExecuteDeleteAsync(cancellationToken);
			await transaction.CommitAsync(cancellationToken);
		});
		await audit.LogAsync("Boards.LinkDeleted", nameof(ProjectBoardLink), linkId.ToString(), new { link.ProjectId, link.ExternalProjectId }, cancellationToken);
	}

	private IQueryable<ProjectBoardLinkDto> Project(IQueryable<ProjectBoardLink> links) => links.AsNoTracking().Select(l => new ProjectBoardLinkDto(
		l.Id,
		l.ProjectId,
		l.Project.Code,
		l.Project.Name,
		l.BoardConnectionId,
		l.ExternalProjectId,
		l.ExternalProjectName,
		l.Filter,
		l.ImportClosedDays,
		db.Set<WorkItem>().Count(w => w.ProjectBoardLinkId == l.Id && w.IsActive),
		db.Set<WorkItem>().Where(w => w.ProjectBoardLinkId == l.Id).Max(w => w.ExternalChangedAt)));

	private static void Apply(ProjectBoardLink link, SaveProjectBoardLinkRequest request)
	{
		link.ProjectId = request.ProjectId;
		link.ExternalProjectId = request.ExternalProjectId.Trim();
		link.ExternalProjectName = string.IsNullOrWhiteSpace(request.ExternalProjectName) ? null : request.ExternalProjectName.Trim();
		link.Filter = string.IsNullOrWhiteSpace(request.Filter) ? null : request.Filter.Trim();
		link.ImportClosedDays = request.ImportClosedDays;
	}

	private async Task EnsureProjectAsync(Guid projectId, CancellationToken cancellationToken)
	{
		await access.EnsureProjectAsync(projectId, cancellationToken);
		if (!await db.Set<Project>().AnyAsync(p => p.Id == projectId, cancellationToken))
			throw new NotFoundException();
	}

	private async Task EnsureUniqueAsync(Guid connectionId, SaveProjectBoardLinkRequest request, Guid? exceptId, CancellationToken cancellationToken)
	{
		var external = request.ExternalProjectId.Trim();
		if (await db.Set<ProjectBoardLink>().AnyAsync(l => l.BoardConnectionId == connectionId && l.ProjectId == request.ProjectId
			&& l.ExternalProjectId == external && l.Id != exceptId, cancellationToken))
			throw new QuorumException(ErrorCodes.Boards.LinkDuplicated, 409);
	}
}
