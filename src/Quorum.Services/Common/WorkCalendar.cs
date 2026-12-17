using Quorum.Model.Absences;
using Quorum.Model.People;
using Quorum.Model.Settings;

namespace Quorum.Services.Common;

/// <summary>What a day is for a person.</summary>
public enum DayType
{
	/// <summary>Full working day.</summary>
	Working,

	/// <summary>Working day with an approved half-day absence.</summary>
	HalfDay,

	/// <summary>Outside the work week (weekend).</summary>
	NonWorking,

	Holiday,

	/// <summary>Approved full-day absence.</summary>
	Absence,

	/// <summary>Before the hire date or after the exit date of the person.</summary>
	OutOfContract,
}

/// <param name="ExpectedHours">Hours expected to be logged (workday, half workday or 0).</param>
/// <param name="Detail">Name of the holiday or of the absence type.</param>
/// <param name="AbsenceHours">
/// Hours of the workday covered by a holiday or an approved absence (workday, half workday or 0). They are never logged: they are what the
/// workday loses, so <c>ExpectedHours + AbsenceHours</c> is the workday of a working-week day.
/// </param>
public sealed record CalendarDay(DateOnly Date, DayType Type, decimal ExpectedHours, string? Detail = null, decimal AbsenceHours = 0m)
{
	/// <summary>How much it counts as a working day (1, 0.5 or 0).</summary>
	public decimal WorkingFraction => Type switch
	{
		DayType.Working => 1m,
		DayType.HalfDay => 0.5m,
		_ => 0m,
	};

	public bool IsWorking => Type is DayType.Working or DayType.HalfDay;
}

/// <summary>Work calendar of a person in a range (inclusive).</summary>
public sealed class PersonCalendar(Guid personId, decimal workdayHours, IReadOnlyList<CalendarDay> days)
{
	public Guid PersonId { get; } = personId;
	public decimal WorkdayHours { get; } = workdayHours;
	public IReadOnlyList<CalendarDay> Days { get; } = days;

	/// <summary>Working days (a half-day absence counts 0.5).</summary>
	public decimal WorkingDays => Days.Sum(d => d.WorkingFraction);

	/// <summary>Capacity in hours: working days times workday (absences and holidays already discounted).</summary>
	public decimal ExpectedHours => Days.Sum(d => d.ExpectedHours);

	/// <summary>Hours of the workday covered by holidays and approved absences.</summary>
	public decimal AbsenceHours => Days.Sum(d => d.AbsenceHours);

	/// <summary>Contract hours of the working-week days before discounting absences: expected plus absence hours.</summary>
	public decimal ContractHours => ExpectedHours + AbsenceHours;

	public CalendarDay? Day(DateOnly date) => Days.FirstOrDefault(d => d.Date == date);

	public bool IsWorking(DateOnly date) => Day(date)?.IsWorking == true;
}

/// <summary>Approved absence that affects the calendar.</summary>
public sealed record AbsenceCalendar(DateOnly From, DateOnly To, bool HalfDay, string? Type = null);

/// <summary>Holiday: <paramref name="Province"/> null = national.</summary>
public sealed record CalendarHoliday(DateOnly Date, string Name, string? Province = null);

/// <summary>
/// Working days per person: the company work week (<see cref="CompanyProfile.WorkWeek"/>) minus national holidays and those of the person's
/// province, minus approved absences, within their employment period (hire/exit). Used by TimeTracking (incomplete days, overtime), Absences
/// (days of a request) and Reports (capacity and occupancy).
/// </summary>
public interface IWorkCalendar
{
	Task<PersonCalendar> GetAsync(Guid personId, DateOnly from, DateOnly to, CancellationToken cancellationToken = default);

	Task<IReadOnlyDictionary<Guid, PersonCalendar>> GetAsync(IReadOnlyCollection<Guid> personIds, DateOnly from, DateOnly to, CancellationToken cancellationToken = default);

	/// <summary>Company working days in the range for a province (no absences or employment period): useful to count the days of a request.</summary>
	Task<decimal> CountWorkingDaysAsync(DateOnly from, DateOnly to, string? province = null, CancellationToken cancellationToken = default);
}

/// <summary>Pure calendar calculation (no database): covered by unit tests.</summary>
public static class WorkCalendarCalculation
{
	public static IReadOnlyList<CalendarDay> Calculate(
		DateOnly from,
		DateOnly to,
		WorkDays week,
		decimal workday,
		IEnumerable<CalendarHoliday> holidays,
		IEnumerable<AbsenceCalendar> absences,
		string? province = null,
		DateOnly? hire = null,
		DateOnly? exit = null)
	{
		if (to < from)
			return [];

		var holidaysApplicable = holidays
			.Where(f => f.Province is null || (province is not null && string.Equals(f.Province, province, StringComparison.OrdinalIgnoreCase)))
			.GroupBy(f => f.Date)
			.ToDictionary(g => g.Key, g => g.First().Name);
		var listAbsences = absences.ToList();

		var days = new List<CalendarDay>(to.DayNumber - from.DayNumber + 1);
		for (var date = from; date <= to; date = date.AddDays(1))
		{
			if ((hire is { } i && date < i) || (exit is { } e && date > e))
			{
				days.Add(new CalendarDay(date, DayType.OutOfContract, 0m));
				continue;
			}
			if (!week.Includes(date.DayOfWeek))
			{
				days.Add(new CalendarDay(date, DayType.NonWorking, 0m));
				continue;
			}
			if (holidaysApplicable.TryGetValue(date, out var holiday))
			{
				days.Add(new CalendarDay(date, DayType.Holiday, 0m, holiday, workday));
				continue;
			}
			var absence = listAbsences.FirstOrDefault(a => a.From <= date && date <= a.To && !a.HalfDay)
				?? listAbsences.FirstOrDefault(a => a.From <= date && date <= a.To);
			if (absence is null)
				days.Add(new CalendarDay(date, DayType.Working, workday));
			else if (absence.HalfDay)
				days.Add(new CalendarDay(date, DayType.HalfDay, workday / 2m, absence.Type, workday / 2m));
			else
				days.Add(new CalendarDay(date, DayType.Absence, 0m, absence.Type, workday));
		}
		return days;
	}
}

/// <summary>Database implementation: company, people, holidays and approved absences.</summary>
public sealed class WorkCalendar(QuorumDbContext db) : IWorkCalendar
{
	public async Task<PersonCalendar> GetAsync(Guid personId, DateOnly from, DateOnly to, CancellationToken cancellationToken = default)
	{
		var result = await GetAsync([personId], from, to, cancellationToken);
		return result.TryGetValue(personId, out var calendar)
			? calendar
			: throw new NotFoundException();
	}

	public async Task<IReadOnlyDictionary<Guid, PersonCalendar>> GetAsync(IReadOnlyCollection<Guid> personIds, DateOnly from, DateOnly to, CancellationToken cancellationToken = default)
	{
		var company = await CompanyAsync(cancellationToken);
		var ids = personIds.Distinct().ToList();
		var people = await db.Set<Person>().AsNoTracking()
			.Where(p => ids.Contains(p.Id))
			.Select(p => new { p.Id, p.Province, p.HireDate, p.TerminationDate, p.WorkdayHours })
			.ToListAsync(cancellationToken);
		var holidays = await HolidaysAsync(from, to, cancellationToken);
		var absences = await db.Set<AbsenceRequest>().AsNoTracking()
			.Where(a => ids.Contains(a.PersonId) && a.Status == AbsenceStatus.Approved && a.StartDate <= to && a.EndDate >= from)
			.Select(a => new { a.PersonId, a.StartDate, a.EndDate, a.HalfDay, Type = a.AbsenceType.Name })
			.ToListAsync(cancellationToken);

		return people.ToDictionary(p => p.Id, p =>
		{
			var workday = p.WorkdayHours ?? company.WorkdayHours;
			var own = absences.Where(a => a.PersonId == p.Id).Select(a => new AbsenceCalendar(a.StartDate, a.EndDate, a.HalfDay, a.Type));
			var days = WorkCalendarCalculation.Calculate(from, to, company.WorkWeek, workday, holidays, own, p.Province, p.HireDate, p.TerminationDate);
			return new PersonCalendar(p.Id, workday, days);
		});
	}

	public async Task<decimal> CountWorkingDaysAsync(DateOnly from, DateOnly to, string? province = null, CancellationToken cancellationToken = default)
	{
		var company = await CompanyAsync(cancellationToken);
		var holidays = await HolidaysAsync(from, to, cancellationToken);
		return WorkCalendarCalculation.Calculate(from, to, company.WorkWeek, company.WorkdayHours, holidays, [], province).Sum(d => d.WorkingFraction);
	}

	private async Task<CompanyProfile> CompanyAsync(CancellationToken cancellationToken) =>
		await db.Set<CompanyProfile>().AsNoTracking().FirstOrDefaultAsync(cancellationToken) ?? new CompanyProfile();

	private async Task<List<CalendarHoliday>> HolidaysAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken) =>
		await db.Set<Holiday>().AsNoTracking()
			.Where(h => h.Date >= from && h.Date <= to)
			.Select(h => new CalendarHoliday(h.Date, h.Name, h.Province))
			.ToListAsync(cancellationToken);
}
