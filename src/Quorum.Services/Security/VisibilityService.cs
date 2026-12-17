using System.Linq.Expressions;
using Quorum.Contracts.Security;
using Quorum.Model.People;
using Quorum.Model.Projects;
using Quorum.Model.Security;

namespace Quorum.Services.Security;

/// <summary>Area-wide reach of a user (one permission per area; the Administrator has every area).</summary>
[Flags]
public enum ScopeAreas
{
	None = 0,
	/// <summary>People.ViewAll: every person and team.</summary>
	People = 1,
	/// <summary>Projects.ViewAll: every project and client.</summary>
	Projects = 2,
	/// <summary>TimeTracking.ViewAll: the hours of every person.</summary>
	Hours = 4,
	/// <summary>Absences.ViewAll: the absences of every person.</summary>
	Absences = 8,
	/// <summary>Boards.ConfigureAll: the board connections of every team.</summary>
	Boards = 16,
	Everything = People | Projects | Hours | Absences | Boards,
}

/// <summary>
/// What a user reaches. <see cref="All"/>: the Administrator sees everything. Otherwise two circles of people:
/// <list type="bullet">
/// <item><see cref="Self"/> plus <see cref="Team"/>, "their people": those who report to them (the whole ManagerId chain), the current members of
/// the teams they lead and the current assignees of the projects they manage. Acting on someone (approving, team hours, feedback) uses this
/// circle. <see cref="Team"/> does not include the person themselves.</item>
/// <item><see cref="DirectoryPersonIds"/>: their people plus the current members of every team they belong to or lead (<see cref="TeamIds"/>).
/// The directory, the pickers and the team views use this circle.</item>
/// </list>
/// Projects: <see cref="ProjectIds"/>, the projects of their teams, the ones they manage and the ones they are or were assigned to. Area-wide
/// permissions (<see cref="Areas"/>) lift the limit of one area.
/// </summary>
public sealed class VisibleScope(bool all, Guid? self, IReadOnlySet<Guid> team)
{
	private static readonly IReadOnlySet<Guid> Empty = new HashSet<Guid>();

	public static readonly VisibleScope Everyone = new(true, null, Empty) { Areas = ScopeAreas.Everything };
	public static readonly VisibleScope Nobody = new(false, null, Empty);

	public bool All { get; } = all;
	public Guid? Self { get; } = self;
	public IReadOnlySet<Guid> Team { get; } = team;

	/// <summary>Area-wide permissions of the user.</summary>
	public ScopeAreas Areas { get; init; }

	/// <summary>Active teams the user currently belongs to or leads.</summary>
	public IReadOnlySet<Guid> TeamIds { get; init; } = Empty;

	/// <summary>Active teams the user leads.</summary>
	public IReadOnlySet<Guid> LedTeamIds { get; init; } = Empty;

	/// <summary>Current members of <see cref="TeamIds"/> (and their leads).</summary>
	public IReadOnlySet<Guid> TeamMates { get; init; } = Empty;

	/// <summary>Projects of their teams, managed by them or where they are or were assigned.</summary>
	public IReadOnlySet<Guid> ProjectIds { get; init; } = Empty;

	/// <summary>Projects they manage or that belong to a team they lead (where they act as a lead).</summary>
	public IReadOnlySet<Guid> LedProjectIds { get; init; } = Empty;

	public bool Has(ScopeAreas area) => All || (Areas & area) == area;

	public bool SeesAllPeople => Has(ScopeAreas.People);
	public bool SeesAllProjects => Has(ScopeAreas.Projects);

	/// <summary>Own person + their people (empty if <see cref="All"/>: use <see cref="Includes"/> or <see cref="Filter{T}"/>).</summary>
	public IReadOnlySet<Guid> PersonIds => Self is { } s ? Team.Append(s).ToHashSet() : Team;

	/// <summary>Own person, their people and their team mates.</summary>
	public IReadOnlySet<Guid> DirectoryPersonIds => PersonIds.Concat(TeamMates).ToHashSet();

	/// <summary>Sees the person (it is themselves, one of their people, or they are an administrator).</summary>
	public bool Includes(Guid personId) => All || personId == Self || Team.Contains(personId);

	/// <summary>Is one of their people (not counting themselves).</summary>
	public bool IncludesInTeam(Guid personId) => All || Team.Contains(personId);

	/// <summary>The person is in the directory of the user (People.ViewAll, themselves, their people or a team mate).</summary>
	public bool SeesPerson(Guid personId) => SeesAllPeople || Includes(personId) || TeamMates.Contains(personId);

	/// <summary>The user belongs to or leads the team (or has People.ViewAll).</summary>
	public bool SeesTeam(Guid teamId) => SeesAllPeople || TeamIds.Contains(teamId);

	/// <summary>The user reaches the project (or has Projects.ViewAll).</summary>
	public bool SeesProject(Guid projectId) => SeesAllProjects || ProjectIds.Contains(projectId);

	/// <summary>Filters a query by the person of each row: <c>scope.Filter(db.Set&lt;TimeEntry&gt;(), e =&gt; e.PersonId)</c>.</summary>
	public IQueryable<T> Filter<T>(IQueryable<T> source, Expression<Func<T, Guid>> personId) =>
		All ? source : source.Where(In(PersonIds, personId));

	/// <summary>Filters a query to the directory of the user (see <see cref="SeesPerson"/>).</summary>
	public IQueryable<T> FilterDirectory<T>(IQueryable<T> source, Expression<Func<T, Guid>> personId) =>
		SeesAllPeople ? source : source.Where(In(DirectoryPersonIds, personId));

	/// <summary>Filters a query to the teams of the user (see <see cref="SeesTeam"/>).</summary>
	public IQueryable<T> FilterTeams<T>(IQueryable<T> source, Expression<Func<T, Guid>> teamId) =>
		SeesAllPeople ? source : source.Where(In(TeamIds, teamId));

	/// <summary>Filters a query to the projects of the user (see <see cref="SeesProject"/>).</summary>
	public IQueryable<T> FilterProjects<T>(IQueryable<T> source, Expression<Func<T, Guid>> projectId) =>
		SeesAllProjects ? source : source.Where(In(ProjectIds, projectId));

	private static Expression<Func<T, bool>> In<T>(IReadOnlySet<Guid> set, Expression<Func<T, Guid>> key)
	{
		var ids = set.ToList();
		var contains = Expression.Call(typeof(Enumerable), nameof(Enumerable.Contains), [typeof(Guid)], Expression.Constant(ids), key.Body);
		return Expression.Lambda<Func<T, bool>>(contains, key.Parameters);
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

	/// <summary>Forgets the scope computed for this request (after a change that alters it, such as creating a project or a team).</summary>
	void Reset();
}

/// <summary>Minimal data to compute the scope (the service builds it with database queries).</summary>
public sealed record VisibilityData(
	IReadOnlyCollection<(Guid PersonId, Guid? ManagerId)> People,
	IReadOnlyCollection<(Guid TeamId, Guid? LeadPersonId)> Teams,
	IReadOnlyCollection<(Guid TeamId, Guid PersonId, DateOnly From, DateOnly? To)> TeamMembers,
	IReadOnlyCollection<(Guid ProjectId, Guid? ManagerPersonId)> Projects,
	IReadOnlyCollection<(Guid ProjectId, Guid PersonId, DateOnly From, DateOnly? To)> Assignments)
{
	/// <summary>Team of each project (projects without a team are left out).</summary>
	public IReadOnlyCollection<(Guid ProjectId, Guid TeamId)> ProjectTeams { get; init; } = [];
}

/// <summary>Pure scope calculation (covered by unit tests).</summary>
public static class VisibilityRules
{
	public static VisibleScope Compute(bool isAdministrator, Guid? personId, DateOnly today, VisibilityData data, ScopeAreas areas = ScopeAreas.None)
	{
		if (isAdministrator)
			return VisibleScope.Everyone;
		if (personId is not { } me)
			return new VisibleScope(false, null, new HashSet<Guid>()) { Areas = areas };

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
		var currentMembers = data.TeamMembers.Where(m => IsCurrent(m.From, m.To, today)).ToList();
		foreach (var member in currentMembers.Where(m => ledTeams.Contains(m.TeamId)))
			team.Add(member.PersonId);

		// Current assignees of the projects they manage.
		var managedProjects = data.Projects.Where(p => p.ManagerPersonId == me).Select(p => p.ProjectId).ToHashSet();
		foreach (var assignment in data.Assignments.Where(a => managedProjects.Contains(a.ProjectId) && IsCurrent(a.From, a.To, today)))
			team.Add(assignment.PersonId);

		team.Remove(me);

		// Teams they belong to or lead, and the people in them.
		var teamIds = currentMembers.Where(m => m.PersonId == me).Select(m => m.TeamId).Concat(ledTeams).ToHashSet();
		var mates = currentMembers.Where(m => teamIds.Contains(m.TeamId)).Select(m => m.PersonId)
			.Concat(data.Teams.Where(t => teamIds.Contains(t.TeamId) && t.LeadPersonId is not null).Select(t => t.LeadPersonId!.Value))
			.ToHashSet();

		// Projects of their teams, managed by them or where they are or were assigned.
		var ledProjects = managedProjects.Concat(data.ProjectTeams.Where(p => ledTeams.Contains(p.TeamId)).Select(p => p.ProjectId)).ToHashSet();
		var projects = ledProjects
			.Concat(data.ProjectTeams.Where(p => teamIds.Contains(p.TeamId)).Select(p => p.ProjectId))
			.Concat(data.Assignments.Where(a => a.PersonId == me).Select(a => a.ProjectId))
			.ToHashSet();

		return new VisibleScope(false, me, team)
		{
			Areas = areas,
			TeamIds = teamIds,
			LedTeamIds = ledTeams,
			TeamMates = mates,
			ProjectIds = projects,
			LedProjectIds = ledProjects,
		};
	}

	/// <summary>Area-wide reach given by the permissions of the user.</summary>
	public static ScopeAreas AreasOf(Func<string, bool> hasPermission)
	{
		var areas = ScopeAreas.None;
		if (hasPermission(QuorumPermissions.People.ViewAll))
			areas |= ScopeAreas.People;
		if (hasPermission(QuorumPermissions.Projects.ViewAll))
			areas |= ScopeAreas.Projects;
		if (hasPermission(QuorumPermissions.TimeTracking.ViewAll))
			areas |= ScopeAreas.Hours;
		if (hasPermission(QuorumPermissions.Absences.ViewAll))
			areas |= ScopeAreas.Absences;
		if (hasPermission(QuorumPermissions.Boards.ConfigureAll))
			areas |= ScopeAreas.Boards;
		return areas;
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
			.Select(u => new
			{
				u.PersonId,
				IsAdmin = u.UserRoles.Any(r => r.Role.Name == QuorumPermissions.Roles.Administrator),
				Permissions = u.UserRoles.SelectMany(r => r.Role.Permissions.Select(p => p.Permission)).ToList(),
			})
			.FirstOrDefaultAsync(cancellationToken);
		if (user is null)
			return VisibleScope.Nobody;
		if (user.IsAdmin)
			return VisibleScope.Everyone;
		var areas = VisibilityRules.AreasOf(user.Permissions.Contains);
		if (user.PersonId is not { } me)
			return new VisibleScope(false, null, new HashSet<Guid>()) { Areas = areas };

		var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
		// Only what can affect this person: the whole hierarchy table (it is small: one row per person), the teams they belong to or lead and
		// the projects they manage, belong to their teams or are assigned to them.
		var people = (await db.Set<Person>().AsNoTracking().Where(p => p.ManagerId != null).Select(p => new { p.Id, p.ManagerId }).ToListAsync(cancellationToken))
			.Select(p => (p.Id, p.ManagerId)).ToList();
		var teams = (await db.Set<Team>().AsNoTracking()
				.Where(t => t.IsActive && (t.LeadPersonId == me || t.Members.Any(m => m.PersonId == me && m.From <= today && (m.To == null || m.To >= today))))
				.Select(t => new { t.Id, t.LeadPersonId }).ToListAsync(cancellationToken))
			.Select(t => (t.Id, t.LeadPersonId)).ToList();
		var teamIds = teams.Select(t => t.Id).ToList();
		var members = (await db.Set<TeamMember>().AsNoTracking().Where(m => teamIds.Contains(m.TeamId)).Select(m => new { m.TeamId, m.PersonId, m.From, m.To }).ToListAsync(cancellationToken))
			.Select(m => (m.TeamId, m.PersonId, m.From, m.To)).ToList();
		var projects = await db.Set<Project>().AsNoTracking()
			.Where(p => p.ManagerPersonId == me || (p.TeamId != null && teamIds.Contains(p.TeamId.Value)) || p.Assignments.Any(a => a.PersonId == me))
			.Select(p => new { p.Id, p.ManagerPersonId, p.TeamId }).ToListAsync(cancellationToken);
		var managedIds = projects.Where(p => p.ManagerPersonId == me).Select(p => p.Id).ToList();
		var assignments = (await db.Set<ProjectAssignment>().AsNoTracking().Where(a => managedIds.Contains(a.ProjectId) || a.PersonId == me)
				.Select(a => new { a.ProjectId, a.PersonId, a.From, a.To }).ToListAsync(cancellationToken))
			.Select(a => (a.ProjectId, a.PersonId, a.From, a.To)).ToList();

		var data = new VisibilityData(people, teams, members, projects.Select(p => (p.Id, p.ManagerPersonId)).ToList(), assignments)
		{
			ProjectTeams = projects.Where(p => p.TeamId is not null).Select(p => (p.Id, p.TeamId!.Value)).ToList(),
		};
		return VisibilityRules.Compute(false, me, today, data, areas);
	}

	public void Reset() => _current = null;

	public async Task<bool> CanSeeAsync(Guid personId, CancellationToken cancellationToken = default) =>
		(await GetScopeAsync(cancellationToken)).Includes(personId);

	public async Task<bool> CanActOnAsync(Guid personId, string permission, CancellationToken cancellationToken = default)
	{
		var scope = await GetScopeAsync(cancellationToken);
		if (scope.All)
			return true;
		if (!currentUser.HasPermission(permission))
			return false;
		// Seeing the hours of everyone (TimeTracking.ViewAll) reaches anybody for team views, never for approving.
		if (permission == QuorumPermissions.TimeTracking.ViewTeam && scope.Has(ScopeAreas.Hours))
			return personId != scope.Self;
		return scope.IncludesInTeam(personId);
	}

	public async Task EnsureCanActOnAsync(Guid personId, string permission, CancellationToken cancellationToken = default)
	{
		if (!await CanActOnAsync(personId, permission, cancellationToken))
			throw new ForbiddenException();
	}
}
