using Quorum.Model.People;
using Quorum.Model.Settings;

namespace Quorum.Services.Common;

/// <summary>Cost hour de una person current en una date.</summary>
public sealed record CurrentHourlyCost(Guid PersonId, DateOnly EffectiveFrom, decimal MonthlyCost, decimal MonthlyHours, decimal HourlyCost, string Currency);

/// <summary>
/// Cost hour de una person en una date D = <see cref="PersonCostRate"/> current en D (último ValidFrom &lt;= D): MonthlyCost / MonthlyHours.
/// Lo usan People (al save un cost), Reports (cost de imputaciones, margin) y RAG (margin).
/// </summary>
public interface IHourlyCost
{
	/// <summary>Null si la person no has cost loaded current en la date.</summary>
	Task<CurrentHourlyCost?> GetAsync(Guid personId, DateOnly date, CancellationToken cancellationToken = default);

	/// <summary>Cost hour convertido a <paramref name="currency"/> with la cotización del día (o la última previous). Null si falta cost o cotización.</summary>
	Task<decimal?> GetInCurrencyAsync(Guid personId, DateOnly date, string currency, CancellationToken cancellationToken = default);

	/// <summary>All las rates de varias people (para calculate muchas imputaciones with <see cref="HourlyCostCalculation.Current"/> sin ir a la base por each una).</summary>
	Task<IReadOnlyDictionary<Guid, IReadOnlyList<PersonCostRate>>> RatesAsync(IReadOnlyCollection<Guid> personIds, CancellationToken cancellationToken = default);
}

public static class HourlyCostCalculation
{
	/// <summary>Días hábiles average de un month, para las hours monthly por default.</summary>
	public const decimal AverageWorkingDaysPerMonth = 21m;

	/// <summary>TimeTracking monthly por default: workday * 21.</summary>
	public static decimal DefaultMonthlyHours(decimal workday) => workday * AverageWorkingDaysPerMonth;

	/// <summary>Cost hour (4 decimales). 0 si no hay hours monthly.</summary>
	public static decimal HourlyCost(decimal monthlyCost, decimal monthlyHours) =>
		monthlyHours <= 0 ? 0m : Math.Round(monthlyCost / monthlyHours, 4, MidpointRounding.AwayFromZero);

	/// <summary>Rate current en la date: la de mayor ValidFrom que no sea posterior. Null si no hay.</summary>
	public static PersonCostRate? Current(IEnumerable<PersonCostRate> rates, DateOnly date) =>
		rates.Where(t => t.ValidFrom <= date).OrderByDescending(t => t.ValidFrom).FirstOrDefault();

	public static CurrentHourlyCost? CurrentCost(Guid personId, IEnumerable<PersonCostRate> rates, DateOnly date) =>
		Current(rates, date) is { } t
			? new CurrentHourlyCost(personId, t.ValidFrom, t.MonthlyCost, t.MonthlyHours, HourlyCost(t.MonthlyCost, t.MonthlyHours), t.Currency)
			: null;

	/// <summary>Completa HourlyCost (y MonthlyHours si viene en 0) before de save una rate.</summary>
	public static void Complete(PersonCostRate rate, decimal workday)
	{
		if (rate.MonthlyHours <= 0)
			rate.MonthlyHours = DefaultMonthlyHours(workday);
		rate.HourlyCost = HourlyCost(rate.MonthlyCost, rate.MonthlyHours);
	}
}

public sealed class HourlyCost(QuorumDbContext db, ICurrencyConverter converter) : IHourlyCost
{
	public async Task<CurrentHourlyCost?> GetAsync(Guid personId, DateOnly date, CancellationToken cancellationToken = default)
	{
		var rate = await db.Set<PersonCostRate>().AsNoTracking()
			.Where(t => t.PersonId == personId && t.ValidFrom <= date)
			.OrderByDescending(t => t.ValidFrom)
			.FirstOrDefaultAsync(cancellationToken);
		return rate is null ? null : HourlyCostCalculation.CurrentCost(personId, [rate], date);
	}

	public async Task<decimal?> GetInCurrencyAsync(Guid personId, DateOnly date, string currency, CancellationToken cancellationToken = default)
	{
		var cost = await GetAsync(personId, date, cancellationToken);
		if (cost is null)
			return null;
		return await converter.ConvertAsync(cost.HourlyCost, cost.Currency, currency, date, cancellationToken);
	}

	public async Task<IReadOnlyDictionary<Guid, IReadOnlyList<PersonCostRate>>> RatesAsync(IReadOnlyCollection<Guid> personIds, CancellationToken cancellationToken = default)
	{
		var ids = personIds.Distinct().ToList();
		var rates = await db.Set<PersonCostRate>().AsNoTracking().Where(t => ids.Contains(t.PersonId)).ToListAsync(cancellationToken);
		return ids.ToDictionary(id => id, id => (IReadOnlyList<PersonCostRate>)rates.Where(t => t.PersonId == id).OrderBy(t => t.ValidFrom).ToList());
	}
}
