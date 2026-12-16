using Quorum.Contracts.Common;
using Quorum.Contracts.Security;
using Quorum.Model.People;
using Quorum.Model.Projects;
using Quorum.Services.Security;

namespace Quorum.Services.Common;

/// <summary>Búsquedas de los selectores compartidos (people y projects), with la rule de visibility.</summary>
public interface ILookupService
{
	Task<IReadOnlyList<LookupItem>> PeopleAsync(string? search, bool includeInactive, int take, CancellationToken cancellationToken = default);
	Task<IReadOnlyList<LookupItem>> ProjectsAsync(string? search, bool includeClosed, int take, CancellationToken cancellationToken = default);
}

public sealed class LookupService(QuorumDbContext db, ICurrentUser currentUser, IVisibilityService visibility, TimeProvider clock) : ILookupService
{
	public async Task<IReadOnlyList<LookupItem>> PeopleAsync(string? search, bool includeInactive, int take, CancellationToken cancellationToken = default)
	{
		var people = db.Set<Person>().AsNoTracking();
		if (!includeInactive)
			people = people.Where(p => p.IsActive);
		if (!currentUser.IsAdministrator && !currentUser.HasPermission(QuorumPermissions.People.View))
			people = (await visibility.GetScopeAsync(cancellationToken)).Filter(people, p => p.Id);
		if (PagingExtensions.LikePattern(search) is { } like)
			people = people.Where(p => EF.Functions.ILike(p.FirstName + " " + p.LastName, like) || EF.Functions.ILike(p.Email, like));
		return await people.OrderBy(p => p.LastName).ThenBy(p => p.FirstName).Take(Math.Clamp(take, 1, 100))
			.Select(p => new LookupItem(p.Id, p.FirstName + " " + p.LastName, p.Email))
			.ToListAsync(cancellationToken);
	}

	public async Task<IReadOnlyList<LookupItem>> ProjectsAsync(string? search, bool includeClosed, int take, CancellationToken cancellationToken = default)
	{
		var projects = db.Set<Project>().AsNoTracking();
		if (!includeClosed)
			projects = projects.Where(p => p.Status != ProjectStatus.Closed);
		if (!currentUser.IsAdministrator && !currentUser.HasPermission(QuorumPermissions.Projects.View))
		{
			var me = currentUser.PersonId;
			var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
			projects = projects.Where(p => p.IsInternal || p.ManagerPersonId == me
				|| p.Assignments.Any(a => a.PersonId == me && a.From <= today && (a.To == null || a.To >= today)));
		}
		if (PagingExtensions.LikePattern(search) is { } like)
			projects = projects.Where(p => EF.Functions.ILike(p.Code, like) || EF.Functions.ILike(p.Name, like));
		return await projects.OrderBy(p => p.Code).Take(Math.Clamp(take, 1, 100))
			.Select(p => new LookupItem(p.Id, p.Code + " · " + p.Name, p.Client != null ? p.Client.Name : null))
			.ToListAsync(cancellationToken);
	}
}
