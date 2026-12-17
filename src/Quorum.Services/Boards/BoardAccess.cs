using Quorum.Contracts.Errors;
using Quorum.Contracts.Security;
using Quorum.Model.Boards;
using Quorum.Model.People;
using Quorum.Services.Security;

namespace Quorum.Services.Boards;

/// <summary>
/// Board connections belong to a team. Seeing a connection (its data, history and links, and syncing it): the members and the lead of its team
/// (with Boards.Sync or Boards.Configure, checked by the API). Configuring it: the lead of its team with Boards.Configure. Boards.ConfigureAll
/// (and the Administrator) sees and configures every connection, also the old ones without a team. Any other connection is 404.
/// </summary>
public interface IBoardAccess
{
	/// <summary>Connections the current user sees.</summary>
	Task<IQueryable<BoardConnection>> VisibleAsync(IQueryable<BoardConnection> source, CancellationToken cancellationToken = default);

	/// <summary>404 if the connection does not exist or the user does not see it.</summary>
	Task EnsureVisibleAsync(Guid connectionId, CancellationToken cancellationToken = default);

	/// <summary>404 if the user does not see the connection, 403 if they see it but do not configure it.</summary>
	Task EnsureManageableAsync(Guid connectionId, CancellationToken cancellationToken = default);

	/// <summary>The user may give a connection to the team: 400 without a team, 404 for a team they do not reach, 403 if they do not lead it.</summary>
	Task EnsureCanOwnAsync(Guid? teamId, CancellationToken cancellationToken = default);

	/// <summary>The user configures the connections of the team.</summary>
	Task<bool> CanManageAsync(Guid? teamId, CancellationToken cancellationToken = default);

	/// <summary>404 if the user does not reach the project (a link can only point to one of their projects).</summary>
	Task EnsureProjectAsync(Guid projectId, CancellationToken cancellationToken = default);
}

public sealed class BoardAccess(QuorumDbContext db, ICurrentUser currentUser, IVisibilityService visibility) : IBoardAccess
{
	public async Task<IQueryable<BoardConnection>> VisibleAsync(IQueryable<BoardConnection> source, CancellationToken cancellationToken = default)
	{
		var scope = await visibility.GetScopeAsync(cancellationToken);
		if (scope.Has(ScopeAreas.Boards))
			return source;
		var teams = scope.TeamIds.ToList();
		return source.Where(c => c.TeamId != null && teams.Contains(c.TeamId.Value));
	}

	public async Task EnsureVisibleAsync(Guid connectionId, CancellationToken cancellationToken = default)
	{
		if (!await (await VisibleAsync(db.Set<BoardConnection>().AsNoTracking(), cancellationToken)).AnyAsync(c => c.Id == connectionId, cancellationToken))
			throw new NotFoundException();
	}

	public async Task EnsureManageableAsync(Guid connectionId, CancellationToken cancellationToken = default)
	{
		var connection = await (await VisibleAsync(db.Set<BoardConnection>().AsNoTracking(), cancellationToken))
			.Where(c => c.Id == connectionId).Select(c => new { c.TeamId }).FirstOrDefaultAsync(cancellationToken)
			?? throw new NotFoundException();
		if (!await CanManageAsync(connection.TeamId, cancellationToken))
			throw new ForbiddenException();
	}

	public async Task EnsureCanOwnAsync(Guid? teamId, CancellationToken cancellationToken = default)
	{
		if (teamId is not { } id)
			throw new ValidationRuleException(ErrorCodes.Boards.TeamRequired);
		var scope = await visibility.GetScopeAsync(cancellationToken);
		if ((!scope.Has(ScopeAreas.Boards) && !scope.TeamIds.Contains(id)) || !await db.Set<Team>().AnyAsync(t => t.Id == id, cancellationToken))
			throw new NotFoundException();
		if (!await CanManageAsync(id, cancellationToken))
			throw new ForbiddenException();
	}

	public async Task<bool> CanManageAsync(Guid? teamId, CancellationToken cancellationToken = default)
	{
		var scope = await visibility.GetScopeAsync(cancellationToken);
		if (scope.Has(ScopeAreas.Boards))
			return true;
		return teamId is { } id && currentUser.HasPermission(QuorumPermissions.Boards.Configure) && scope.LedTeamIds.Contains(id);
	}

	public async Task EnsureProjectAsync(Guid projectId, CancellationToken cancellationToken = default)
	{
		if (!(await visibility.GetScopeAsync(cancellationToken)).SeesProject(projectId))
			throw new NotFoundException();
	}
}
