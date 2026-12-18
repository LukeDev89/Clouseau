using Quorum.Contracts.Projects;
using Quorum.Contracts.Security;
using Quorum.Model.TimeTracking;
using Quorum.Model.People;
using Quorum.Model.Projects;
using Quorum.Services.Security;

namespace Quorum.Services.Projects;

/// <summary>Planned assignment of a person used by the occupancy calculation.</summary>
public sealed record OccupancyAssignment(Guid ProjectId, string Code, string Name, DateOnly From, DateOnly? To, decimal PlannedPercent);

/// <summary>Loaded hours of a person on a project and day.</summary>
public sealed record OccupancyEntry(Guid ProjectId, DateOnly Date, decimal Hours);

/// <summary>
/// Occupancy of a person in a period (pure, unit tested). Capacity = expected hours of the working calendar (working days * workday, minus
/// holidays and approved absences). Planned = for each day, expected hours * planned % of every assignment active that day. Loaded = time
/// entries. Over-allocated when, on some day of the period, the planned % of simultaneous assignments goes over 100 %.
/// </summary>
public static class OccupancyCalculator
{
	public static OccupancyPersonDto Calculate(
		Guid personId,
		string personName,
		string? jobRoleName,
		IReadOnlyList<CalendarDay> days,
		IReadOnlyCollection<OccupancyAssignment> assignments,
		IReadOnlyCollection<OccupancyEntry> entries)
	{
		var capacity = days.Sum(d => d.ExpectedHours);
		var projects = new List<OccupancyProjectDto>();
		foreach (var group in assignments.GroupBy(a => a.ProjectId))
		{
			var first = group.First();
			var planned = days.Sum(d => d.ExpectedHours * group.Where(a => Active(a, d.Date)).Sum(a => a.PlannedPercent) / 100m);
			var percent = group.Where(a => days.Any(d => Active(a, d.Date))).Select(a => a.PlannedPercent).DefaultIfEmpty(0m).Max();
			var loaded = entries.Where(e => e.ProjectId == group.Key).Sum(e => e.Hours);
			projects.Add(new OccupancyProjectDto(group.Key, first.Code, first.Name, percent, Round(planned), loaded));
		}
		// Hours on projects without an assignment (internal projects, for example) also count as loaded.
		foreach (var orphan in entries.Where(e => assignments.All(a => a.ProjectId != e.ProjectId)).GroupBy(e => e.ProjectId))
			projects.Add(new OccupancyProjectDto(orphan.Key, string.Empty, string.Empty, 0m, 0m, orphan.Sum(e => e.Hours)));

		var plannedHours = Round(projects.Sum(p => p.PlannedHours));
		var loadedHours = entries.Sum(e => e.Hours);
		var maxDailyPercent = days.Select(d => assignments.Where(a => Active(a, d.Date)).Sum(a => a.PlannedPercent)).DefaultIfEmpty(0m).Max();
		return new OccupancyPersonDto(
			personId,
			personName,
			jobRoleName,
			capacity,
			plannedHours,
			capacity > 0 ? Round(plannedHours / capacity * 100m) : null,
			loadedHours,
			capacity > 0 ? Round(loadedHours / capacity * 100m) : null,
			maxDailyPercent > 100m || (capacity > 0 && plannedHours > capacity),
			projects.OrderByDescending(p => p.PlannedHours).ThenByDescending(p => p.LoadedHours).ToList());
	}

	private static bool Active(OccupancyAssignment a, DateOnly day) => a.From <= day && (a.To is null || a.To >= day);

	private static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}

public interface IOccupancyService
{
	Task<TeamOccupancyDto> TeamAsync(int year, int month, CancellationToken cancellationToken = default);
}

/// <summary>
/// Occupancy of the people the current user sees (Team page): the Administrator and TimeTracking.ViewAll, every active person; anyone else,
/// their people (IVisibilityService) and themselves. Needs one of TimeTracking.ViewTeam, TimeTracking.Approve, Absences.Approve or Projects.Assign.
/// </summary>
public sealed class OccupancyService(QuorumDbContext db, ICurrentUser currentUser, IVisibilityService visibility, IWorkCalendar calendar) : IOccupancyService
{
	public static readonly string[] Permissions =
	[
		QuorumPermissions.TimeTracking.ViewTeam, QuorumPermissions.TimeTracking.Approve, QuorumPermissions.Absences.Approve, QuorumPermissions.Projects.Assign,
	];

	public async Task<TeamOccupancyDto> TeamAsync(int year, int month, CancellationToken cancellationToken = default)
	{
		if (!currentUser.IsAdministrator && !Permissions.Any(currentUser.HasPermission))
			throw new ForbiddenException();
		if (year is < 2000 or > 2100 || month is < 1 or > 12)
			throw new ValidationRuleException();
		var from = new DateOnly(year, month, 1);
		var to = from.AddMonths(1).AddDays(-1);

		var scope = await visibility.GetScopeAsync(cancellationToken);
		var people = (scope.Has(ScopeAreas.Hours) ? db.Set<Person>().AsNoTracking() : scope.Filter(db.Set<Person>().AsNoTracking(), p => p.Id))
			.Where(p => p.IsActive && p.HireDate <= to && (p.TerminationDate == null || p.TerminationDate >= from));
		var persons = await people.OrderBy(p => p.LastName).ThenBy(p => p.FirstName)
			.Select(p => new { p.Id, Name = p.FirstName + " " + p.LastName, Role = p.JobRole.Name })
			.ToListAsync(cancellationToken);
		var ids = persons.Select(p => p.Id).ToList();
		if (ids.Count == 0)
			return new TeamOccupancyDto(year, month, []);

		var calendars = await calendar.GetAsync(ids, from, to, cancellationToken);
		var assignments = await db.Set<ProjectAssignment>().AsNoTracking()
			.Where(a => ids.Contains(a.PersonId) && a.From <= to && (a.To == null || a.To >= from) && a.Project.Status != ProjectStatus.Closed)
			.Select(a => new { a.PersonId, a.ProjectId, a.Project.Code, a.Project.Name, a.From, a.To, a.PlannedAllocationPercent })
			.ToListAsync(cancellationToken);
		var entries = await db.Set<TimeEntry>().AsNoTracking()
			.Where(e => ids.Contains(e.PersonId) && e.Date >= from && e.Date <= to)
			.GroupBy(e => new { e.PersonId, e.ProjectId, e.Date, e.Project.Code, e.Project.Name })
			.Select(g => new { g.Key.PersonId, g.Key.ProjectId, g.Key.Date, g.Key.Code, g.Key.Name, Hours = g.Sum(e => e.Hours) })
			.ToListAsync(cancellationToken);
		var projectNames = entries.Select(e => (e.ProjectId, e.Code, e.Name)).Concat(assignments.Select(a => (a.ProjectId, a.Code, a.Name)))
			.DistinctBy(p => p.ProjectId).ToDictionary(p => p.ProjectId, p => (p.Code, p.Name));

		var result = persons.Select(p =>
		{
			var days = calendars.TryGetValue(p.Id, out var c) ? c.Days : [];
			var own = assignments.Where(a => a.PersonId == p.Id).Select(a => new OccupancyAssignment(a.ProjectId, a.Code, a.Name, a.From, a.To, a.PlannedAllocationPercent)).ToList();
			var loaded = entries.Where(e => e.PersonId == p.Id).Select(e => new OccupancyEntry(e.ProjectId, e.Date, e.Hours)).ToList();
			var dto = OccupancyCalculator.Calculate(p.Id, p.Name, p.Role, days, own, loaded);
			// Name the projects that only have hours (no assignment).
			return dto with
			{
				Projects = dto.Projects.Select(x => x.Code.Length == 0 && projectNames.TryGetValue(x.ProjectId, out var n) ? x with { Code = n.Code, Name = n.Name } : x).ToList(),
			};
		}).ToList();
		return new TeamOccupancyDto(year, month, result);
	}
}
