using Quorum.Model.Ausencias;
using Quorum.Model.Personas;
using Quorum.Model.Sistema;

namespace Quorum.Services.Comun;

/// <summary>Qué es un día para una persona.</summary>
public enum TipoDia
{
	/// <summary>Día hábil completo.</summary>
	Habil,

	/// <summary>Día hábil con media jornada de ausencia aprobada.</summary>
	MedioDia,

	/// <summary>Fuera de la semana laboral (fin de semana).</summary>
	NoLaborable,

	Feriado,

	/// <summary>Ausencia aprobada de día completo.</summary>
	Ausencia,

	/// <summary>Antes del ingreso o después del egreso de la persona.</summary>
	FueraDeVinculo,
}

/// <param name="HorasEsperadas">Horas que se espera que cargue (jornada, media jornada o 0).</param>
/// <param name="Detalle">Nombre del feriado o del tipo de ausencia.</param>
public sealed record DiaCalendario(DateOnly Fecha, TipoDia Tipo, decimal HorasEsperadas, string? Detalle = null)
{
	/// <summary>Cuánto cuenta como día hábil (1, 0,5 o 0).</summary>
	public decimal FraccionHabil => Tipo switch
	{
		TipoDia.Habil => 1m,
		TipoDia.MedioDia => 0.5m,
		_ => 0m,
	};

	public bool EsHabil => Tipo is TipoDia.Habil or TipoDia.MedioDia;
}

/// <summary>Calendario laboral de una persona en un rango (inclusive).</summary>
public sealed class CalendarioPersona(Guid personId, decimal jornadaHoras, IReadOnlyList<DiaCalendario> dias)
{
	public Guid PersonId { get; } = personId;
	public decimal JornadaHoras { get; } = jornadaHoras;
	public IReadOnlyList<DiaCalendario> Dias { get; } = dias;

	/// <summary>Días hábiles (una ausencia de medio día cuenta 0,5).</summary>
	public decimal DiasHabiles => Dias.Sum(d => d.FraccionHabil);

	/// <summary>Capacidad en horas: días hábiles por jornada.</summary>
	public decimal HorasEsperadas => Dias.Sum(d => d.HorasEsperadas);

	public DiaCalendario? Dia(DateOnly fecha) => Dias.FirstOrDefault(d => d.Fecha == fecha);

	public bool EsHabil(DateOnly fecha) => Dia(fecha)?.EsHabil == true;
}

/// <summary>Ausencia aprobada que afecta el calendario.</summary>
public sealed record AusenciaCalendario(DateOnly Desde, DateOnly Hasta, bool MedioDia, string? Tipo = null);

/// <summary>Feriado: <paramref name="Provincia"/> null = nacional.</summary>
public sealed record FeriadoCalendario(DateOnly Fecha, string Nombre, string? Provincia = null);

/// <summary>
/// Días hábiles por persona: semana laboral de la empresa (<see cref="CompanyProfile.WorkWeek"/>) menos feriados nacionales y de la provincia de
/// la persona, menos ausencias aprobadas, dentro de su vínculo (ingreso/egreso). Lo usan Horas (días incompletos, horas extra), Ausencias
/// (días de una solicitud) y Reportes (capacidad y ocupación).
/// </summary>
public interface ICalendarioLaboral
{
	Task<CalendarioPersona> ObtenerAsync(Guid personId, DateOnly desde, DateOnly hasta, CancellationToken cancellationToken = default);

	Task<IReadOnlyDictionary<Guid, CalendarioPersona>> ObtenerAsync(IReadOnlyCollection<Guid> personIds, DateOnly desde, DateOnly hasta, CancellationToken cancellationToken = default);

	/// <summary>Días hábiles de la empresa en el rango para una provincia (sin ausencias ni vínculo): útil para contar días de una solicitud.</summary>
	Task<decimal> ContarDiasHabilesAsync(DateOnly desde, DateOnly hasta, string? provincia = null, CancellationToken cancellationToken = default);
}

/// <summary>Cálculo puro del calendario (sin base de datos): se prueba con unitarios.</summary>
public static class CalendarioLaboralCalculo
{
	public static IReadOnlyList<DiaCalendario> Calcular(
		DateOnly desde,
		DateOnly hasta,
		WorkDays semana,
		decimal jornada,
		IEnumerable<FeriadoCalendario> feriados,
		IEnumerable<AusenciaCalendario> ausencias,
		string? provincia = null,
		DateOnly? ingreso = null,
		DateOnly? egreso = null)
	{
		if (hasta < desde)
			return [];

		var feriadosAplicables = feriados
			.Where(f => f.Provincia is null || (provincia is not null && string.Equals(f.Provincia, provincia, StringComparison.OrdinalIgnoreCase)))
			.GroupBy(f => f.Fecha)
			.ToDictionary(g => g.Key, g => g.First().Nombre);
		var listaAusencias = ausencias.ToList();

		var dias = new List<DiaCalendario>(hasta.DayNumber - desde.DayNumber + 1);
		for (var fecha = desde; fecha <= hasta; fecha = fecha.AddDays(1))
		{
			if ((ingreso is { } i && fecha < i) || (egreso is { } e && fecha > e))
			{
				dias.Add(new DiaCalendario(fecha, TipoDia.FueraDeVinculo, 0m));
				continue;
			}
			if (!semana.Includes(fecha.DayOfWeek))
			{
				dias.Add(new DiaCalendario(fecha, TipoDia.NoLaborable, 0m));
				continue;
			}
			if (feriadosAplicables.TryGetValue(fecha, out var feriado))
			{
				dias.Add(new DiaCalendario(fecha, TipoDia.Feriado, 0m, feriado));
				continue;
			}
			var ausencia = listaAusencias.FirstOrDefault(a => a.Desde <= fecha && fecha <= a.Hasta && !a.MedioDia)
				?? listaAusencias.FirstOrDefault(a => a.Desde <= fecha && fecha <= a.Hasta);
			if (ausencia is null)
				dias.Add(new DiaCalendario(fecha, TipoDia.Habil, jornada));
			else if (ausencia.MedioDia)
				dias.Add(new DiaCalendario(fecha, TipoDia.MedioDia, jornada / 2m, ausencia.Tipo));
			else
				dias.Add(new DiaCalendario(fecha, TipoDia.Ausencia, 0m, ausencia.Tipo));
		}
		return dias;
	}
}

/// <summary>Implementación sobre la base: empresa, personas, feriados y ausencias aprobadas.</summary>
public sealed class CalendarioLaboral(QuorumDbContext db) : ICalendarioLaboral
{
	public async Task<CalendarioPersona> ObtenerAsync(Guid personId, DateOnly desde, DateOnly hasta, CancellationToken cancellationToken = default)
	{
		var result = await ObtenerAsync([personId], desde, hasta, cancellationToken);
		return result.TryGetValue(personId, out var calendario)
			? calendario
			: throw new NotFoundException("No se encontró la persona.");
	}

	public async Task<IReadOnlyDictionary<Guid, CalendarioPersona>> ObtenerAsync(IReadOnlyCollection<Guid> personIds, DateOnly desde, DateOnly hasta, CancellationToken cancellationToken = default)
	{
		var empresa = await EmpresaAsync(cancellationToken);
		var ids = personIds.Distinct().ToList();
		var personas = await db.Set<Person>().AsNoTracking()
			.Where(p => ids.Contains(p.Id))
			.Select(p => new { p.Id, p.Province, p.HireDate, p.TerminationDate, p.WorkdayHours })
			.ToListAsync(cancellationToken);
		var feriados = await FeriadosAsync(desde, hasta, cancellationToken);
		var ausencias = await db.Set<AbsenceRequest>().AsNoTracking()
			.Where(a => ids.Contains(a.PersonId) && a.Status == AbsenceStatus.Approved && a.StartDate <= hasta && a.EndDate >= desde)
			.Select(a => new { a.PersonId, a.StartDate, a.EndDate, a.HalfDay, Tipo = a.AbsenceType.Name })
			.ToListAsync(cancellationToken);

		return personas.ToDictionary(p => p.Id, p =>
		{
			var jornada = p.WorkdayHours ?? empresa.WorkdayHours;
			var propias = ausencias.Where(a => a.PersonId == p.Id).Select(a => new AusenciaCalendario(a.StartDate, a.EndDate, a.HalfDay, a.Tipo));
			var dias = CalendarioLaboralCalculo.Calcular(desde, hasta, empresa.WorkWeek, jornada, feriados, propias, p.Province, p.HireDate, p.TerminationDate);
			return new CalendarioPersona(p.Id, jornada, dias);
		});
	}

	public async Task<decimal> ContarDiasHabilesAsync(DateOnly desde, DateOnly hasta, string? provincia = null, CancellationToken cancellationToken = default)
	{
		var empresa = await EmpresaAsync(cancellationToken);
		var feriados = await FeriadosAsync(desde, hasta, cancellationToken);
		return CalendarioLaboralCalculo.Calcular(desde, hasta, empresa.WorkWeek, empresa.WorkdayHours, feriados, [], provincia).Sum(d => d.FraccionHabil);
	}

	private async Task<CompanyProfile> EmpresaAsync(CancellationToken cancellationToken) =>
		await db.Set<CompanyProfile>().AsNoTracking().FirstOrDefaultAsync(cancellationToken) ?? new CompanyProfile();

	private async Task<List<FeriadoCalendario>> FeriadosAsync(DateOnly desde, DateOnly hasta, CancellationToken cancellationToken) =>
		await db.Set<Holiday>().AsNoTracking()
			.Where(h => h.Date >= desde && h.Date <= hasta)
			.Select(h => new FeriadoCalendario(h.Date, h.Name, h.Province))
			.ToListAsync(cancellationToken);
}
