using System.Linq.Expressions;
using Quorum.Contracts.Security;
using Quorum.Model.People;
using Quorum.Model.Projects;
using Quorum.Model.Security;

namespace Quorum.Services.Security;

/// <summary>
/// People a user sees. <see cref="All"/>: the Administrator sees everyone. Otherwise, <see cref="Self"/> (their person) plus <see cref="Team"/>: those
/// who report to them (the whole ManagerId chain), the current members of the teams they lead and the current assignees of the projects they
/// manage. <see cref="Team"/> does not include the person themselves.
/// </summary>
public sealed class VisibleScope(bool all, Guid? self, IReadOnlySet<Guid> team)
{
	public static readonly VisibleScope Everyone = new(true, null, new HashSet<Guid>());
	public static readonly VisibleScope Nobody = new(false, null, new HashSet<Guid>());

	public bool All { get; } = all;
	public Guid? Self { get; } = self;
	public IReadOnlySet<Guid> Team { get; } = team;

	/// <summary>Own person + their people (empty if <see cref="All"/>: use <see cref="Includes"/> or <see cref="Filter{T}"/>).</summary>
	public IReadOnlySet<Guid> PersonIds => Self is { } s ? Team.Append(s).ToHashSet() : Team;

	/// <summary>Sees the person (it is themselves, one of their people, or they are an administrator).</summary>
	public bool Includes(Guid personId) => All || personId == Self || Team.Contains(personId);

	/// <summary>Is one of their people (not counting themselves).</summary>
	public bool IncludesInTeam(Guid personId) => All || Team.Contains(personId);

	/// <summary>Filters a query by the person of each row: <c>scope.Filter(db.Set&lt;TimeEntry&gt;(), e =&gt; e.PersonId)</c>.</summary>
	public IQueryable<T> Filter<T>(IQueryable<T> source, Expression<Func<T, Guid>> personId)
	{
		if (All)
			return source;
		var ids = PersonIds.ToList();
		var contains = Expression.Call(typeof(Enumerable), nameof(Enumerable.Contains), [typeof(Guid)], Expression.Constant(ids), personId.Body);
		return source.Where(Expression.Lambda<Func<T, bool>>(contains, personId.Parameters));
	}
}

/// <summary>
/// Single visibility rule (docs/ESPECIFICACION.md, Visibility). Used by every module: a collaborator sees their own; a manager sees their
/// people and, with TimeTracking.ViewTeam or Absences.Approve, acts on them; the Administrator sees everything.
/// </summary>
public interface IVisibilityService
{
	/// <summary>Scope of the current user (computed once per request).</summary>
	Task<VisibleScope> GetScopeAsync(CancellationToken cancellationToken = default);

	/// <summary>Scope of any user (workers, reminders).</summary>
	Task<VisibleScope> GetScopeForUserAsync(Guid userId, CancellationToken cancellationToken = default);

	/// <summary>The current user sees the person.</summary>
	Task<bool> CanSeeAsync(Guid personId, CancellationToken cancellationToken = default);

	/// <summary>
	/// The current user can exercise <paramref name="permission"/> (for example TimeTracking.Approve) on the person: has the permission and the person is
	/// one of their people (not on themselves), or is an Administrator.
	/// </summary>
	Task<bool> CanActOnAsync(Guid personId, string permission, CancellationToken cancellationToken = default);

	/// <summary>Like <see cref="CanActOnAsync"/> but throws 403 (<see cref="ForbiddenException"/>).</summary>
	Task EnsureCanActOnAsync(Guid personId, string permission, CancellationToken cancellationToken = default);
}

/// <summary>Minimal data to compute the scope (the service builds it with database queries).</summary>
public sealed record VisibilityData(
	IReadOnlyCollection<(Guid PersonId, Guid? ManagerId)> People,
	IReadOnlyCollection<(Guid TeamId, Guid? LeadPersonId)> Teams,
	IReadOnlyCollection<(Guid TeamId, Guid PersonId, DateOnly From, DateOnly? To)> TeamMembers,
	IReadOnlyCollection<(Guid ProjectId, Guid? ManagerPersonId)> Projects,
	IReadOnlyCollection<(Guid ProjectId, Guid PersonId, DateOnly From, DateOnly? To)> Assignments);

/// <summary>Pure scope calculation (covered by unit tests).</summary>
public static class VisibilityRules
{
	public static VisibleScope Compute(bool isAdministrator, Guid? personId, DateOnly today, VisibilityData data)
	{
		if (isAdministrator)
			return VisibleScope.Everyone;
		if (personId is not { } me)
			return VisibleScope.Nobody;

		var team = new HashSet<Guid>();

		// ManagerId chain (every level), cycle-proof.
		var reports = data.People.Where(p => p.ManagerId is not null).ToLookup(p => p.ManagerId!.Value, p => p.PersonId);
		var pending = new Queue<Guid>([me]);
		var visited = new HashSet<Guid> { me };
		while (pending.Count > 0)
		{
			foreach (var report in reports[pending.Dequeue()].Where(visited.Add))
			{
				team.Add(report);
				pending.Enqueue(report);
			}
		}

		// Current members of the teams they lead.
		var ledTeams = data.Teams.Where(t => t.LeadPersonId == me).Select(t => t.TeamId).ToHashSet();
		foreach (var member in data.TeamMembers.Where(m => ledTeams.Contains(m.TeamId) && IsCurrent(m.From, m.To, today)))
			team.Add(member.PersonId);

		// Current assignees of the projects they manage.
		var managedProjects = data.Projects.Where(p => p.ManagerPersonId == me).Select(p => p.ProjectId).ToHashSet();
		foreach (var assignment in data.Assignments.Where(a => managedProjects.Contains(a.ProjectId) && IsCurrent(a.From, a.To, today)))
			team.Add(assignment.PersonId);

		team.Remove(me);
		return new VisibleScope(false, me, team);
	}

	private static bool IsCurrent(DateOnly from, DateOnly? to, DateOnly today) => from <= today && (to is null || to >= today);
}

public sealed class VisibilityService(QuorumDbContext db, ICurrentUser currentUser, TimeProvider clock) : IVisibilityService
{
	private VisibleScope? _current;

	public async Task<VisibleScope> GetScopeAsync(CancellationToken cancellationToken = default)
	{
		if (_current is not null)
			return _current;
		if (currentUser.UserId is not { } userId)
			return VisibleScope.Nobody;
		_current = await GetScopeForUserAsync(userId, cancellationToken);
		return _current;
	}

	public async Task<VisibleScope> GetScopeForUserAsync(Guid userId, CancellationToken cancellationToken = default)
	{
		var user = await db.Set<User>().AsNoTracking()
			.Where(u => u.Id == userId)
			.Select(u => new { u.PersonId, IsAdmin = u.UserRoles.Any(r => r.Role.Name == QuorumPermissions.Roles.Administrator) })
			.FirstOrDefaultAsync(cancellationToken);
		if (user is null)
			return VisibleScope.Nobody;
		if (user.IsAdmin)
			return VisibleScope.Everyone;
		if (user.PersonId is not { } me)
			return VisibleScope.Nobody;

		var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
		// Only what can affect this person: the whole hierarchy table (it is small: one row per person) and the teams/projects they lead.
		var people = (await db.Set<Person>().AsNoTracking().Where(p => p.ManagerId != null).Select(p => new { p.Id, p.ManagerId }).ToListAsync(cancellationToken))
			.Select(p => (p.Id, p.ManagerId)).ToList();
		var teams = (await db.Set<Team>().AsNoTracking().Where(t => t.LeadPersonId == me && t.IsActive).Select(t => new { t.Id, t.LeadPersonId }).ToListAsync(cancellationToken))
			.Select(t => (t.Id, t.LeadPersonId)).ToList();
		var teamIds = teams.Select(t => t.Id).ToList();
		var members = (await db.Set<TeamMember>().AsNoTracking().Where(m => teamIds.Contains(m.TeamId)).Select(m => new { m.TeamId, m.PersonId, m.From, m.To }).ToListAsync(cancellationToken))
			.Select(m => (m.TeamId, m.PersonId, m.From, m.To)).ToList();
		var projects = (await db.Set<Project>().AsNoTracking().Where(p => p.ManagerPersonId == me).Select(p => new { p.Id, p.ManagerPersonId }).ToListAsync(cancellationToken))
			.Select(p => (p.Id, p.ManagerPersonId)).ToList();
		var projectIds = projects.Select(p => p.Id).ToList();
		var assignments = (await db.Set<ProjectAssignment>().AsNoTracking().Where(a => projectIds.Contains(a.ProjectId)).Select(a => new { a.ProjectId, a.PersonId, a.From, a.To }).ToListAsync(cancellationToken))
			.Select(a => (a.ProjectId, a.PersonId, a.From, a.To)).ToList();

		return VisibilityRules.Compute(false, me, today, new VisibilityData(people, teams, members, projects, assignments));
	}

	public async Task<bool> CanSeeAsync(Guid personId, CancellationToken cancellationToken = default) =>
		(await GetScopeAsync(cancellationToken)).Includes(personId);

	public async Task<bool> CanActOnAsync(Guid personId, string permission, CancellationToken cancellationToken = default)
	{
		var scope = await GetScopeAsync(cancellationToken);
		if (scope.All)
			return true;
		return currentUser.HasPermission(permission) && scope.IncludesInTeam(personId);
	}

	public async Task EnsureCanActOnAsync(Guid personId, string permission, CancellationToken cancellationToken = default)
	{
		if (!await CanActOnAsync(personId, permission, cancellationToken))
			throw new ForbiddenException("La persona no es de tu equipo o no tenés el permiso necesario.");
	}
}
