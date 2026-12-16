using System.Linq.Expressions;
using Quorum.Contracts.Seguridad;
using Quorum.Model.Personas;
using Quorum.Model.Proyectos;
using Quorum.Model.Seguridad;

namespace Quorum.Services.Seguridad;

/// <summary>
/// Gente que ve un usuario. <see cref="All"/>: el Administrador ve a todos. Si no, <see cref="Self"/> (su persona) más <see cref="Team"/>: quienes
/// le reportan (toda la cadena de ManagerId), los miembros vigentes de los equipos que lidera y los asignados vigentes a los proyectos que
/// gestiona. <see cref="Team"/> no incluye a la propia persona.
/// </summary>
public sealed class VisibleScope(bool all, Guid? self, IReadOnlySet<Guid> team)
{
	public static readonly VisibleScope Everyone = new(true, null, new HashSet<Guid>());
	public static readonly VisibleScope Nobody = new(false, null, new HashSet<Guid>());

	public bool All { get; } = all;
	public Guid? Self { get; } = self;
	public IReadOnlySet<Guid> Team { get; } = team;

	/// <summary>Propia persona + su gente (vacío si <see cref="All"/>: usar <see cref="Includes"/> o <see cref="Filter{T}"/>).</summary>
	public IReadOnlySet<Guid> PersonIds => Self is { } s ? Team.Append(s).ToHashSet() : Team;

	/// <summary>Ve a la persona (es él, es de su gente o es administrador).</summary>
	public bool Includes(Guid personId) => All || personId == Self || Team.Contains(personId);

	/// <summary>Es de su gente (sin contarse a sí mismo).</summary>
	public bool IncludesInTeam(Guid personId) => All || Team.Contains(personId);

	/// <summary>Filtra una consulta por la persona de cada fila: <c>scope.Filter(db.Set&lt;TimeEntry&gt;(), e =&gt; e.PersonId)</c>.</summary>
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
/// Regla única de visibilidad (docs/ESPECIFICACION.md, Visibilidad). La usan todos los módulos: un colaborador ve lo propio; un gestor ve a su
/// gente y, con Horas.VerEquipo o Ausencias.Aprobar, actúa sobre ella; el Administrador ve todo.
/// </summary>
public interface IVisibilityService
{
	/// <summary>Alcance del usuario actual (se calcula una vez por pedido).</summary>
	Task<VisibleScope> GetScopeAsync(CancellationToken cancellationToken = default);

	/// <summary>Alcance de cualquier usuario (workers, recordatorios).</summary>
	Task<VisibleScope> GetScopeForUserAsync(Guid userId, CancellationToken cancellationToken = default);

	/// <summary>El usuario actual ve a la persona.</summary>
	Task<bool> CanSeeAsync(Guid personId, CancellationToken cancellationToken = default);

	/// <summary>
	/// El usuario actual puede ejercer <paramref name="permission"/> (por ejemplo Horas.Aprobar) sobre la persona: tiene el permiso y la persona es
	/// de su gente (no sobre sí mismo), o es Administrador.
	/// </summary>
	Task<bool> CanActOnAsync(Guid personId, string permission, CancellationToken cancellationToken = default);

	/// <summary>Como <see cref="CanActOnAsync"/> pero lanza 403 (<see cref="ForbiddenException"/>).</summary>
	Task EnsureCanActOnAsync(Guid personId, string permission, CancellationToken cancellationToken = default);
}

/// <summary>Datos mínimos para calcular el alcance (los arma el servicio con consultas a la base).</summary>
public sealed record VisibilityData(
	IReadOnlyCollection<(Guid PersonId, Guid? ManagerId)> People,
	IReadOnlyCollection<(Guid TeamId, Guid? LeadPersonId)> Teams,
	IReadOnlyCollection<(Guid TeamId, Guid PersonId, DateOnly From, DateOnly? To)> TeamMembers,
	IReadOnlyCollection<(Guid ProjectId, Guid? ManagerPersonId)> Projects,
	IReadOnlyCollection<(Guid ProjectId, Guid PersonId, DateOnly From, DateOnly? To)> Assignments);

/// <summary>Cálculo puro del alcance (probado con unitarios).</summary>
public static class VisibilityRules
{
	public static VisibleScope Compute(bool isAdministrator, Guid? personId, DateOnly today, VisibilityData data)
	{
		if (isAdministrator)
			return VisibleScope.Everyone;
		if (personId is not { } me)
			return VisibleScope.Nobody;

		var team = new HashSet<Guid>();

		// Cadena de ManagerId (todos los niveles), a prueba de ciclos.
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

		// Miembros vigentes de los equipos que lidera.
		var ledTeams = data.Teams.Where(t => t.LeadPersonId == me).Select(t => t.TeamId).ToHashSet();
		foreach (var member in data.TeamMembers.Where(m => ledTeams.Contains(m.TeamId) && IsCurrent(m.From, m.To, today)))
			team.Add(member.PersonId);

		// Asignados vigentes a los proyectos que gestiona.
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
			.Select(u => new { u.PersonId, IsAdmin = u.UserRoles.Any(r => r.Role.Name == QuorumPermissions.Roles.Administrador) })
			.FirstOrDefaultAsync(cancellationToken);
		if (user is null)
			return VisibleScope.Nobody;
		if (user.IsAdmin)
			return VisibleScope.Everyone;
		if (user.PersonId is not { } me)
			return VisibleScope.Nobody;

		var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
		// Solo lo que puede afectar a esta persona: toda la tabla de jerarquía (es chica: una fila por persona) y los equipos/proyectos que lidera.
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
