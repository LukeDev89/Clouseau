using Quorum.Contracts.Errors;
using Quorum.Contracts.Security;
using Quorum.Model.People;
using Quorum.Model.Projects;
using Quorum.Model.Security;
using Quorum.Model.Settings;
using Quorum.Services.Security;

namespace Quorum.Services.Absences;

/// <summary>
/// Who can do what in the Absences module, on top of <see cref="IVisibilityService"/>:
/// <list type="bullet">
/// <item>Approvers (Absences.Approve) act on their people (manager chain, teams they lead, projects they manage), never on themselves.</item>
/// <item>HR (Absences.Configure, the RRHH role) has company-wide scope in this module: approves anyone, sees the whole calendar and every attachment.</item>
/// <item>The Administrator sees and does everything.</item>
/// </list>
/// </summary>
public interface IAbsenceAccess
{
	/// <summary>Today in the company time zone.</summary>
	Task<DateOnly> TodayAsync(CancellationToken cancellationToken = default);

	/// <summary>Person of the current user or 400 if the user has none (for example, the initial admin).</summary>
	Guid RequirePersonId();

	/// <summary>Administrator or HR: sees everyone in the module.</summary>
	Task<bool> HasCompanyScopeAsync(CancellationToken cancellationToken = default);

	Task<bool> CanApproveAsync(Guid personId, CancellationToken cancellationToken = default);

	/// <summary>Owner, their approvers, HR or administrator.</summary>
	Task<bool> CanSeeAttachmentAsync(Guid personId, CancellationToken cancellationToken = default);

	/// <summary>Filters requests to the ones the current user may decide (excluding their own unless administrator).</summary>
	Task<IQueryable<Model.Absences.AbsenceRequest>> ApprovableAsync(IQueryable<Model.Absences.AbsenceRequest> source, CancellationToken cancellationToken = default);
}

public sealed class AbsenceAccess(QuorumDbContext db, ICurrentUser currentUser, IVisibilityService visibility, TimeProvider clock) : IAbsenceAccess
{
	private DateOnly? _today;

	public async Task<DateOnly> TodayAsync(CancellationToken cancellationToken = default)
	{
		if (_today is { } cached)
			return cached;
		var zoneId = await db.Set<CompanyProfile>().AsNoTracking().Select(c => c.Timezone).FirstOrDefaultAsync(cancellationToken);
		var now = clock.GetUtcNow();
		if (!string.IsNullOrWhiteSpace(zoneId) && TimeZoneInfo.TryFindSystemTimeZoneById(zoneId, out var zone))
			now = TimeZoneInfo.ConvertTime(now, zone);
		_today = DateOnly.FromDateTime(now.DateTime);
		return _today.Value;
	}

	public Guid RequirePersonId() =>
		currentUser.PersonId ?? throw new QuorumException(ErrorCodes.Absences.NoPerson, "Tu usuario no está vinculado a una persona.", 400);

	public async Task<bool> HasCompanyScopeAsync(CancellationToken cancellationToken = default) =>
		currentUser.HasPermission(QuorumPermissions.Absences.Configure) || (await visibility.GetScopeAsync(cancellationToken)).All;

	public async Task<bool> CanApproveAsync(Guid personId, CancellationToken cancellationToken = default)
	{
		var scope = await visibility.GetScopeAsync(cancellationToken);
		if (scope.All)
			return true;
		if (personId == currentUser.PersonId || !currentUser.HasPermission(QuorumPermissions.Absences.Approve))
			return false;
		return currentUser.HasPermission(QuorumPermissions.Absences.Configure) || scope.IncludesInTeam(personId);
	}

	public async Task<bool> CanSeeAttachmentAsync(Guid personId, CancellationToken cancellationToken = default) =>
		personId == currentUser.PersonId
		|| await HasCompanyScopeAsync(cancellationToken)
		|| await CanApproveAsync(personId, cancellationToken);

	public async Task<IQueryable<Model.Absences.AbsenceRequest>> ApprovableAsync(IQueryable<Model.Absences.AbsenceRequest> source, CancellationToken cancellationToken = default)
	{
		var scope = await visibility.GetScopeAsync(cancellationToken);
		if (scope.All)
			return source;
		if (!currentUser.HasPermission(QuorumPermissions.Absences.Approve))
			return source.Where(_ => false);
		var me = currentUser.PersonId;
		if (currentUser.HasPermission(QuorumPermissions.Absences.Configure))
			return source.Where(r => r.PersonId != me);
		var team = scope.Team.ToList();
		return source.Where(r => team.Contains(r.PersonId));
	}
}

/// <summary>
/// Users to notify about a person's request: the inverse of the visibility rule (managers up the chain, leads of the person's current
/// teams and managers of the projects they are assigned to) that hold Absences.Approve. If nobody qualifies, HR (Absences.Configure).
/// </summary>
public sealed class AbsenceApproverFinder(QuorumDbContext db)
{
	public async Task<IReadOnlyList<Guid>> FindUserIdsAsync(Guid personId, DateOnly today, CancellationToken cancellationToken = default)
	{
		var candidates = new HashSet<Guid>();

		var managers = await db.Set<Person>().AsNoTracking().Where(p => p.ManagerId != null)
			.Select(p => new { p.Id, p.ManagerId }).ToDictionaryAsync(p => p.Id, p => p.ManagerId!.Value, cancellationToken);
		var current = personId;
		while (managers.TryGetValue(current, out var manager) && candidates.Add(manager))
			current = manager;

		var leads = await db.Set<TeamMember>().AsNoTracking()
			.Where(m => m.PersonId == personId && m.From <= today && (m.To == null || m.To >= today) && m.Team.IsActive && m.Team.LeadPersonId != null)
			.Select(m => m.Team.LeadPersonId!.Value).ToListAsync(cancellationToken);
		candidates.UnionWith(leads);

		var projectManagers = await db.Set<ProjectAssignment>().AsNoTracking()
			.Where(a => a.PersonId == personId && a.From <= today && (a.To == null || a.To >= today) && a.Project.ManagerPersonId != null)
			.Select(a => a.Project.ManagerPersonId!.Value).ToListAsync(cancellationToken);
		candidates.UnionWith(projectManagers);
		candidates.Remove(personId);

		var ids = candidates.ToList();
		var approvers = await db.Set<User>().AsNoTracking()
			.Where(u => u.IsActive && u.PersonId != null && ids.Contains(u.PersonId.Value)
				&& u.UserRoles.Any(r => r.Role.Name == QuorumPermissions.Roles.Administrator || r.Role.Permissions.Any(p => p.Permission == QuorumPermissions.Absences.Approve)))
			.Select(u => u.Id).ToListAsync(cancellationToken);
		if (approvers.Count > 0)
			return approvers;

		return await db.Set<User>().AsNoTracking()
			.Where(u => u.IsActive && u.PersonId != personId
				&& u.UserRoles.Any(r => r.Role.Permissions.Any(p => p.Permission == QuorumPermissions.Absences.Configure)))
			.Select(u => u.Id).ToListAsync(cancellationToken);
	}

	/// <summary>User of the person (to notify the requester).</summary>
	public async Task<Guid?> UserOfPersonAsync(Guid personId, CancellationToken cancellationToken = default) =>
		await db.Set<User>().AsNoTracking().Where(u => u.PersonId == personId && u.IsActive).Select(u => (Guid?)u.Id).FirstOrDefaultAsync(cancellationToken);
}
