using Quorum.Model.Personas;
using Quorum.Model.Sistema;

namespace Quorum.Services.Comun;

/// <summary>Costo hora de una persona vigente en una fecha.</summary>
public sealed record CostoHoraVigente(Guid PersonId, DateOnly VigenteDesde, decimal CostoMensual, decimal HorasMensuales, decimal CostoHora, string Moneda);

/// <summary>
/// Costo hora de una persona en una fecha D = <see cref="PersonCostRate"/> vigente en D (último ValidFrom &lt;= D): MonthlyCost / MonthlyHours.
/// Lo usan Personas (al guardar un costo), Reportes (costo de imputaciones, margen) y RAG (margen).
/// </summary>
public interface ICostoHora
{
	/// <summary>Null si la persona no tiene costo cargado vigente en la fecha.</summary>
	Task<CostoHoraVigente?> ObtenerAsync(Guid personId, DateOnly fecha, CancellationToken cancellationToken = default);

	/// <summary>Costo hora convertido a <paramref name="moneda"/> con la cotización del día (o la última anterior). Null si falta costo o cotización.</summary>
	Task<decimal?> ObtenerEnMonedaAsync(Guid personId, DateOnly fecha, string moneda, CancellationToken cancellationToken = default);

	/// <summary>Todas las tarifas de varias personas (para calcular muchas imputaciones con <see cref="CostoHoraCalculo.Vigente"/> sin ir a la base por cada una).</summary>
	Task<IReadOnlyDictionary<Guid, IReadOnlyList<PersonCostRate>>> TarifasAsync(IReadOnlyCollection<Guid> personIds, CancellationToken cancellationToken = default);
}

public static class CostoHoraCalculo
{
	/// <summary>Días hábiles promedio de un mes, para las horas mensuales por defecto.</summary>
	public const decimal DiasHabilesPromedioPorMes = 21m;

	/// <summary>Horas mensuales por defecto: jornada * 21.</summary>
	public static decimal HorasMensualesPorDefecto(decimal jornada) => jornada * DiasHabilesPromedioPorMes;

	/// <summary>Costo hora (4 decimales). 0 si no hay horas mensuales.</summary>
	public static decimal CostoHora(decimal costoMensual, decimal horasMensuales) =>
		horasMensuales <= 0 ? 0m : Math.Round(costoMensual / horasMensuales, 4, MidpointRounding.AwayFromZero);

	/// <summary>Tarifa vigente en la fecha: la de mayor ValidFrom que no sea posterior. Null si no hay.</summary>
	public static PersonCostRate? Vigente(IEnumerable<PersonCostRate> tarifas, DateOnly fecha) =>
		tarifas.Where(t => t.ValidFrom <= fecha).OrderByDescending(t => t.ValidFrom).FirstOrDefault();

	public static CostoHoraVigente? CostoVigente(Guid personId, IEnumerable<PersonCostRate> tarifas, DateOnly fecha) =>
		Vigente(tarifas, fecha) is { } t
			? new CostoHoraVigente(personId, t.ValidFrom, t.MonthlyCost, t.MonthlyHours, CostoHora(t.MonthlyCost, t.MonthlyHours), t.Currency)
			: null;

	/// <summary>Completa HourlyCost (y MonthlyHours si viene en 0) antes de guardar una tarifa.</summary>
	public static void Completar(PersonCostRate tarifa, decimal jornada)
	{
		if (tarifa.MonthlyHours <= 0)
			tarifa.MonthlyHours = HorasMensualesPorDefecto(jornada);
		tarifa.HourlyCost = CostoHora(tarifa.MonthlyCost, tarifa.MonthlyHours);
	}
}

public sealed class CostoHora(QuorumDbContext db, IConversorMoneda conversor) : ICostoHora
{
	public async Task<CostoHoraVigente?> ObtenerAsync(Guid personId, DateOnly fecha, CancellationToken cancellationToken = default)
	{
		var tarifa = await db.Set<PersonCostRate>().AsNoTracking()
			.Where(t => t.PersonId == personId && t.ValidFrom <= fecha)
			.OrderByDescending(t => t.ValidFrom)
			.FirstOrDefaultAsync(cancellationToken);
		return tarifa is null ? null : CostoHoraCalculo.CostoVigente(personId, [tarifa], fecha);
	}

	public async Task<decimal?> ObtenerEnMonedaAsync(Guid personId, DateOnly fecha, string moneda, CancellationToken cancellationToken = default)
	{
		var costo = await ObtenerAsync(personId, fecha, cancellationToken);
		if (costo is null)
			return null;
		return await conversor.ConvertirAsync(costo.CostoHora, costo.Moneda, moneda, fecha, cancellationToken);
	}

	public async Task<IReadOnlyDictionary<Guid, IReadOnlyList<PersonCostRate>>> TarifasAsync(IReadOnlyCollection<Guid> personIds, CancellationToken cancellationToken = default)
	{
		var ids = personIds.Distinct().ToList();
		var tarifas = await db.Set<PersonCostRate>().AsNoTracking().Where(t => ids.Contains(t.PersonId)).ToListAsync(cancellationToken);
		return ids.ToDictionary(id => id, id => (IReadOnlyList<PersonCostRate>)tarifas.Where(t => t.PersonId == id).OrderBy(t => t.ValidFrom).ToList());
	}
}
