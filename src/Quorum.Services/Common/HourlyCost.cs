using Quorum.Model.People;
using Quorum.Model.Settings;

namespace Quorum.Services.Common;

/// <summary>Hourly cost of a person in force on a date.</summary>
public sealed record CurrentHourlyCost(Guid PersonId, DateOnly EffectiveFrom, decimal MonthlyCost, decimal MonthlyHours, decimal HourlyCost, string Currency);

/// <summary>
/// Hourly cost of a person on a date D = <see cref="PersonCostRate"/> in force on D (latest ValidFrom &lt;= D): MonthlyCost / MonthlyHours.
/// Used by People (when saving a cost), Reports (cost of time entries, margin) and RAG (margin).
/// </summary>
public interface IHourlyCost
{
	/// <summary>Null if the person has no cost in force on the date.</summary>
	Task<CurrentHourlyCost?> GetAsync(Guid personId, DateOnly date, CancellationToken cancellationToken = default);

	/// <summary>Hourly cost converted to <paramref name="currency"/> with the rate of the day (or the latest previous one). Null if the cost or the rate is missing.</summary>
	Task<decimal?> GetInCurrencyAsync(Guid personId, DateOnly date, string currency, CancellationToken cancellationToken = default);

	/// <summary>All the cost rates of several people (to compute many time entries with <see cref="HourlyCostCalculation.Current"/> without querying the database for each one).</summary>
	Task<IReadOnlyDictionary<Guid, IReadOnlyList<PersonCostRate>>> RatesAsync(IReadOnlyCollection<Guid> personIds, CancellationToken cancellationToken = default);
}

public static class HourlyCostCalculation
{
	/// <summary>Average working days in a month, for the default monthly hours.</summary>
	public const decimal AverageWorkingDaysPerMonth = 21m;

	/// <summary>Default monthly hours: workday * 21.</summary>
	public static decimal DefaultMonthlyHours(decimal workday) => workday * AverageWorkingDaysPerMonth;

	/// <summary>Hourly cost (4 decimals). 0 if there are no monthly hours.</summary>
	public static decimal HourlyCost(decimal monthlyCost, decimal monthlyHours) =>
		monthlyHours <= 0 ? 0m : Math.Round(monthlyCost / monthlyHours, 4, MidpointRounding.AwayFromZero);

	/// <summary>Rate in force on the date: the one with the latest ValidFrom that is not after it. Null if there is none.</summary>
	public static PersonCostRate? Current(IEnumerable<PersonCostRate> rates, DateOnly date) =>
		rates.Where(t => t.ValidFrom <= date).OrderByDescending(t => t.ValidFrom).FirstOrDefault();

	public static CurrentHourlyCost? CurrentCost(Guid personId, IEnumerable<PersonCostRate> rates, DateOnly date) =>
		Current(rates, date) is { } t
			? new CurrentHourlyCost(personId, t.ValidFrom, t.MonthlyCost, t.MonthlyHours, HourlyCost(t.MonthlyCost, t.MonthlyHours), t.Currency)
			: null;

	/// <summary>Fills HourlyCost (and MonthlyHours if it is 0) before saving a rate.</summary>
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
