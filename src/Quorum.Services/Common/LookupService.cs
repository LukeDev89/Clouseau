using Quorum.Contracts.Common;
using Quorum.Model.People;
using Quorum.Model.Projects;
using Quorum.Services.Security;

namespace Quorum.Services.Common;

/// <summary>
/// Searches of the shared pickers (people and projects), with the visibility rule: the people of the user's directory (their teams and their
/// people, everyone with People.ViewAll) and the projects they reach (every one with Projects.ViewAll).
/// </summary>
public interface ILookupService
{
	Task<IReadOnlyList<LookupItem>> PeopleAsync(string? search, bool includeInactive, int take, CancellationToken cancellationToken = default);
	Task<IReadOnlyList<LookupItem>> ProjectsAsync(string? search, bool includeClosed, int take, CancellationToken cancellationToken = default);
}

public sealed class LookupService(QuorumDbContext db, IVisibilityService visibility) : ILookupService
{
	public async Task<IReadOnlyList<LookupItem>> PeopleAsync(string? search, bool includeInactive, int take, CancellationToken cancellationToken = default)
	{
		var people = db.Set<Person>().AsNoTracking();
		if (!includeInactive)
			people = people.Where(p => p.IsActive);
		people = (await visibility.GetScopeAsync(cancellationToken)).FilterDirectory(people, p => p.Id);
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
		var scope = await visibility.GetScopeAsync(cancellationToken);
		if (!scope.SeesAllProjects)
		{
			// The projects of the user's teams, managed by them or assigned to them, plus the company-wide internal ones (no team).
			var ids = scope.ProjectIds.ToList();
			projects = projects.Where(p => ids.Contains(p.Id) || (p.IsInternal && p.TeamId == null));
		}
		if (PagingExtensions.LikePattern(search) is { } like)
			projects = projects.Where(p => EF.Functions.ILike(p.Code, like) || EF.Functions.ILike(p.Name, like));
		return await projects.OrderBy(p => p.Code).Take(Math.Clamp(take, 1, 100))
			.Select(p => new LookupItem(p.Id, p.Code + " · " + p.Name, p.Client != null ? p.Client.Name : null))
			.ToListAsync(cancellationToken);
	}
}
