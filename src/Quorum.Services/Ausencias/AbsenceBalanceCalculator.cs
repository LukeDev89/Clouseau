using Quorum.Model.Ausencias;

namespace Quorum.Services.Ausencias;

/// <summary>Balance numbers of one person for one type and period.</summary>
public sealed record BalanceNumbers(Guid? BalanceId, decimal Allowance, decimal Carried, decimal Adjustments, decimal Approved, decimal Pending, string? Notes)
{
	public decimal Available => AbsenceRules.Available(Allowance, Carried, Adjustments, Approved, Pending);
}

/// <summary>
/// Balance of a type in a period: the loaded <see cref="AbsenceBalance"/> (or, if there is none, the type's AnnualAllowanceDays, or its
/// MaxDaysPerYear as a cap) minus the approved and pending requests that start inside the period.
/// </summary>
public sealed class AbsenceBalanceCalculator(QuorumDbContext db)
{
	public static decimal DefaultAllowance(AbsenceType type) => type.AnnualAllowanceDays ?? type.MaxDaysPerYear ?? 0m;

	public async Task<IReadOnlyDictionary<Guid, BalanceNumbers>> ComputeAsync(AbsenceType type, int year, IReadOnlyCollection<Guid> personIds, CancellationToken cancellationToken = default)
	{
		var period = AbsenceRules.PeriodOfYear(year, type.AllowanceStartsMonth);
		var ids = personIds.Distinct().ToList();
		var balances = await db.Set<AbsenceBalance>().AsNoTracking()
			.Where(b => b.AbsenceTypeId == type.Id && b.Year == year && ids.Contains(b.PersonId))
			.ToDictionaryAsync(b => b.PersonId, cancellationToken);
		var used = await db.Set<AbsenceRequest>().AsNoTracking()
			.Where(r => r.AbsenceTypeId == type.Id && ids.Contains(r.PersonId) && r.StartDate >= period.Start && r.StartDate <= period.End
				&& (r.Status == AbsenceStatus.Approved || r.Status == AbsenceStatus.Pending))
			.GroupBy(r => new { r.PersonId, r.Status })
			.Select(g => new { g.Key.PersonId, g.Key.Status, Days = g.Sum(r => r.Days) })
			.ToListAsync(cancellationToken);

		var fallback = DefaultAllowance(type);
		return ids.ToDictionary(id => id, id =>
		{
			var b = balances.GetValueOrDefault(id);
			var approved = used.Where(u => u.PersonId == id && u.Status == AbsenceStatus.Approved).Sum(u => u.Days);
			var pending = used.Where(u => u.PersonId == id && u.Status == AbsenceStatus.Pending).Sum(u => u.Days);
			return b is null
				? new BalanceNumbers(null, fallback, 0, 0, approved, pending, null)
				: new BalanceNumbers(b.Id, b.AllowanceDays, b.CarriedOverDays, b.AdjustmentDays, approved, pending, b.Notes);
		});
	}
}
