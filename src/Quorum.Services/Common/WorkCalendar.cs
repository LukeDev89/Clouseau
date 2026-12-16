using Quorum.Model.Absences;
using Quorum.Model.People;
using Quorum.Model.Settings;

namespace Quorum.Services.Common;

/// <summary>Qué es un día para una person.</summary>
public enum DayType
{
	/// <summary>Día hábil complete.</summary>
	Working,

	/// <summary>Día hábil with media workday de absence approved.</summary>
	HalfDay,

	/// <summary>Outside de la week work (fin de week).</summary>
	NonWorking,

	Holiday,

	/// <summary>Absence approved de día complete.</summary>
	Absence,

	/// <summary>Before del hire o después del exit de la person.</summary>
	OutOfContract,
}

/// <param name="ExpectedHours">TimeTracking que se espera que cargue (workday, media workday o 0).</param>
/// <param name="Detail">Name del holiday o del type de absence.</param>
public sealed record CalendarDay(DateOnly Date, DayType Type, decimal ExpectedHours, string? Detail = null)
{
	/// <summary>Cuánto account como día hábil (1, 0,5 o 0).</summary>
	public decimal WorkingFraction => Type switch
	{
		DayType.Working => 1m,
		DayType.HalfDay => 0.5m,
		_ => 0m,
	};

	public bool IsWorking => Type is DayType.Working or DayType.HalfDay;
}

/// <summary>Calendar work de una person en un range (inclusive).</summary>
public sealed class PersonCalendar(Guid personId, decimal workdayHours, IReadOnlyList<CalendarDay> days)
{
	public Guid PersonId { get; } = personId;
	public decimal WorkdayHours { get; } = workdayHours;
	public IReadOnlyList<CalendarDay> Days { get; } = days;

	/// <summary>Días hábiles (una absence de half día account 0,5).</summary>
	public decimal WorkingDays => Days.Sum(d => d.WorkingFraction);

	/// <summary>Capacity en hours: días hábiles por workday.</summary>
	public decimal ExpectedHours => Days.Sum(d => d.ExpectedHours);

	public CalendarDay? Day(DateOnly date) => Days.FirstOrDefault(d => d.Date == date);

	public bool IsWorking(DateOnly date) => Day(date)?.IsWorking == true;
}

/// <summary>Absence approved que afecta el calendar.</summary>
public sealed record AbsenceCalendar(DateOnly From, DateOnly To, bool HalfDay, string? Type = null);

/// <summary>Holiday: <paramref name="Province"/> null = national.</summary>
public sealed record CalendarHoliday(DateOnly Date, string Name, string? Province = null);

/// <summary>
/// Días hábiles por person: week work de la company (<see cref="CompanyProfile.WorkWeek"/>) less holidays nationalHolidays y de la province de
/// la person, less absences approved, dentro de su vínculo (hire/exit). Lo usan TimeTracking (días incompletos, hours extra), Absences
/// (días de una request) y Reports (capacity y ocupación).
/// </summary>
public interface IWorkCalendar
{
	Task<PersonCalendar> GetAsync(Guid personId, DateOnly from, DateOnly to, CancellationToken cancellationToken = default);

	Task<IReadOnlyDictionary<Guid, PersonCalendar>> GetAsync(IReadOnlyCollection<Guid> personIds, DateOnly from, DateOnly to, CancellationToken cancellationToken = default);

	/// <summary>Días hábiles de la company en el range para una province (sin absences ni vínculo): útil para count días de una request.</summary>
	Task<decimal> CountWorkingDaysAsync(DateOnly from, DateOnly to, string? province = null, CancellationToken cancellationToken = default);
}

/// <summary>Cálculo puro del calendar (sin base de data): se test with unitarios.</summary>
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
				days.Add(new CalendarDay(date, DayType.Holiday, 0m, holiday));
				continue;
			}
			var absence = listAbsences.FirstOrDefault(a => a.From <= date && date <= a.To && !a.HalfDay)
				?? listAbsences.FirstOrDefault(a => a.From <= date && date <= a.To);
			if (absence is null)
				days.Add(new CalendarDay(date, DayType.Working, workday));
			else if (absence.HalfDay)
				days.Add(new CalendarDay(date, DayType.HalfDay, workday / 2m, absence.Type));
			else
				days.Add(new CalendarDay(date, DayType.Absence, 0m, absence.Type));
		}
		return days;
	}
}

/// <summary>Implementación sobre la base: company, people, holidays y absences approved.</summary>
public sealed class WorkCalendar(QuorumDbContext db) : IWorkCalendar
{
	public async Task<PersonCalendar> GetAsync(Guid personId, DateOnly from, DateOnly to, CancellationToken cancellationToken = default)
	{
		var result = await GetAsync([personId], from, to, cancellationToken);
		return result.TryGetValue(personId, out var calendar)
			? calendar
			: throw new NotFoundException("No se encontró la persona.");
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
