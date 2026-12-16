using Quorum.Contracts.Ausencias;
using Quorum.Contracts.Comun;
using Quorum.Model.Ausencias;
using Quorum.Model.Personas;
using Quorum.Model.Sistema;
using Quorum.Services.Seguridad;

namespace Quorum.Services.Ausencias;

/// <summary>
/// Monthly team calendar (people in rows, days in columns). Who appears: company scope (HR or administrator) sees every active person;
/// anyone else sees themselves, their people (visibility rule) and the current members of the teams they belong to.
/// </summary>
public interface ITeamCalendarService
{
	Task<TeamCalendarDto> GetAsync(int year, int month, Guid? teamId, CancellationToken cancellationToken = default);
}

public sealed class TeamCalendarService(QuorumDbContext db, ICurrentUser currentUser, IVisibilityService visibility, IAbsenceAccess access) : ITeamCalendarService
{
	public async Task<TeamCalendarDto> GetAsync(int year, int month, Guid? teamId, CancellationToken cancellationToken = default)
	{
		if (year is < 2000 or > 2100 || month is < 1 or > 12)
			throw new ValidationRuleException("Mes inválido.");
		var from = new DateOnly(year, month, 1);
		var to = from.AddMonths(1).AddDays(-1);
		var today = await access.TodayAsync(cancellationToken);

		var people = db.Set<Person>().AsNoTracking().Where(p => p.IsActive && p.HireDate <= to && (p.TerminationDate == null || p.TerminationDate >= from));
		var teams = db.Set<Team>().AsNoTracking().Where(t => t.IsActive);
		if (!await access.HasCompanyScopeAsync(cancellationToken))
		{
			var scope = await visibility.GetScopeAsync(cancellationToken);
			var visible = scope.PersonIds.ToHashSet();
			if (currentUser.PersonId is { } me)
			{
				var mates = await db.Set<TeamMember>().AsNoTracking()
					.Where(m => m.From <= today && (m.To == null || m.To >= today) && m.Team.IsActive
						&& m.Team.Members.Any(x => x.PersonId == me && x.From <= today && (x.To == null || x.To >= today)))
					.Select(m => m.PersonId).ToListAsync(cancellationToken);
				visible.UnionWith(mates);
			}
			var ids = visible.ToList();
			people = people.Where(p => ids.Contains(p.Id));
			teams = teams.Where(t => t.LeadPersonId != null && ids.Contains(t.LeadPersonId.Value)
				|| t.Members.Any(m => ids.Contains(m.PersonId) && m.From <= today && (m.To == null || m.To >= today)));
		}
		if (teamId is { } team)
			people = people.Where(p => db.Set<TeamMember>().Any(m => m.TeamId == team && m.PersonId == p.Id && m.From <= to && (m.To == null || m.To >= from)));

		var rows = await people.OrderBy(p => p.LastName).ThenBy(p => p.FirstName)
			.Select(p => new { p.Id, Name = p.FirstName + " " + p.LastName, p.Province })
			.Take(500)
			.ToListAsync(cancellationToken);
		var personIds = rows.Select(r => r.Id).ToList();
		var absences = await db.Set<AbsenceRequest>().AsNoTracking()
			.Where(r => personIds.Contains(r.PersonId) && (r.Status == AbsenceStatus.Approved || r.Status == AbsenceStatus.Pending) && r.StartDate <= to && r.EndDate >= from)
			.OrderBy(r => r.StartDate)
			.Select(r => new { r.PersonId, Dto = new TeamCalendarAbsenceDto(r.Id, r.AbsenceTypeId, r.AbsenceType.Name, r.AbsenceType.Color, r.StartDate, r.EndDate, r.HalfDay, r.Status.ToString()) })
			.ToListAsync(cancellationToken);
		var holidays = await db.Set<Holiday>().AsNoTracking().Where(h => h.Date >= from && h.Date <= to).OrderBy(h => h.Date)
			.Select(h => new HolidayDto { Id = h.Id, Date = h.Date, Name = h.Name, Province = h.Province }).ToListAsync(cancellationToken);
		var workWeek = await db.Set<CompanyProfile>().AsNoTracking().Select(c => c.WorkWeek).FirstOrDefaultAsync(cancellationToken);
		if (workWeek == WorkDays.None)
			workWeek = WorkDays.MondayToFriday;
		var teamList = await teams.OrderBy(t => t.Name).Select(t => new LookupItem(t.Id, t.Name, null)).ToListAsync(cancellationToken);
		var types = await db.Set<AbsenceType>().AsNoTracking().Where(t => t.IsActive).OrderBy(t => t.Name)
			.Select(t => new AbsenceTypeLegendDto(t.Id, t.Name, t.Color)).ToListAsync(cancellationToken);

		return new TeamCalendarDto(
			year,
			month,
			Enum.GetValues<DayOfWeek>().Where(d => workWeek.Includes(d)).ToList(),
			holidays,
			rows.Select(r => new TeamCalendarRowDto(r.Id, r.Name, r.Province, absences.Where(a => a.PersonId == r.Id).Select(a => a.Dto).ToList())).ToList(),
			teamList,
			types);
	}
}
