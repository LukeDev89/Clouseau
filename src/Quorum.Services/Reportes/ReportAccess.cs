using Quorum.Contracts.Seguridad;
using Quorum.Model.Clientes;
using Quorum.Model.Horas;
using Quorum.Model.Proyectos;
using Quorum.Services.Seguridad;

namespace Quorum.Services.Reportes;

/// <summary>
/// What the current user can see in the reports. <see cref="Full"/>: Administrator, Proyectos.VerTodos, or Reportes.Costos / Reportes.Rentabilidad
/// (finance-wide permissions): every project and person. Otherwise (a manager): the projects they manage and their people (<see cref="IVisibilityService"/>).
/// </summary>
public sealed class ReportAccess(bool full, Guid? personId, VisibleScope people, IReadOnlySet<Guid> managedProjectIds)
{
	public bool Full { get; } = full;
	public Guid? PersonId { get; } = personId;
	public VisibleScope People { get; } = people;
	public IReadOnlySet<Guid> ManagedProjectIds { get; } = managedProjectIds;

	public bool CanSeeProject(Guid projectId) => Full || ManagedProjectIds.Contains(projectId);

	public bool CanSeePerson(Guid personId) => Full || People.Includes(personId);

	public IQueryable<Project> Projects(IQueryable<Project> source)
	{
		if (Full)
			return source;
		var ids = ManagedProjectIds.ToList();
		return source.Where(p => ids.Contains(p.Id));
	}

	/// <summary>Entries of the user's people or of the projects they manage.</summary>
	public IQueryable<TimeEntry> Entries(IQueryable<TimeEntry> source)
	{
		if (Full)
			return source;
		if (People.All)
			return source;
		var personIds = People.PersonIds.ToList();
		var projectIds = ManagedProjectIds.ToList();
		return source.Where(e => personIds.Contains(e.PersonId) || projectIds.Contains(e.ProjectId));
	}

	/// <summary>Contracts with at least one visible project.</summary>
	public IQueryable<Contract> Contracts(IQueryable<Contract> source, IQueryable<Project> projects)
	{
		if (Full)
			return source;
		var ids = ManagedProjectIds.ToList();
		return source.Where(c => projects.Any(p => p.ContractId == c.Id && ids.Contains(p.Id)));
	}
}

public interface IReportAccessService
{
	Task<ReportAccess> GetAsync(CancellationToken cancellationToken = default);

	/// <summary>Projects whose RAG the user sees: everything with full access or Rag.Configurar, otherwise the managed ones.</summary>
	Task<ReportAccess> GetForRagAsync(CancellationToken cancellationToken = default);
}

public sealed class ReportAccessService(QuorumDbContext db, ICurrentUser currentUser, IVisibilityService visibility) : IReportAccessService
{
	private ReportAccess? _access;
	private ReportAccess? _rag;

	public async Task<ReportAccess> GetAsync(CancellationToken cancellationToken = default) =>
		_access ??= await BuildAsync(IsFull(), cancellationToken);

	public async Task<ReportAccess> GetForRagAsync(CancellationToken cancellationToken = default) =>
		_rag ??= await BuildAsync(IsFull() || currentUser.HasPermission(QuorumPermissions.Rag.Configurar), cancellationToken);

	private bool IsFull() => currentUser.IsAdministrator
		|| currentUser.HasPermission(QuorumPermissions.Proyectos.VerTodos)
		|| currentUser.HasPermission(QuorumPermissions.Reportes.Costos)
		|| currentUser.HasPermission(QuorumPermissions.Reportes.Rentabilidad);

	private async Task<ReportAccess> BuildAsync(bool full, CancellationToken cancellationToken)
	{
		if (full)
			return new ReportAccess(true, currentUser.PersonId, VisibleScope.Everyone, new HashSet<Guid>());
		var scope = await visibility.GetScopeAsync(cancellationToken);
		var me = currentUser.PersonId;
		var managed = me is null
			? []
			: await db.Set<Project>().AsNoTracking().Where(p => p.ManagerPersonId == me).Select(p => p.Id).ToListAsync(cancellationToken);
		return new ReportAccess(false, me, scope, managed.ToHashSet());
	}
}
