using Quorum.Contracts.Ausencias;
using Quorum.Contracts.Comun;
using Quorum.Contracts.Errores;
using Quorum.Model.Ausencias;
using Quorum.Model.Personas;
using Quorum.Model.Seguridad;
using Quorum.Services.Seguridad;

namespace Quorum.Services.Ausencias;

/// <summary>Configuration > Absence types and balances.</summary>
public interface IAbsenceConfigurationService
{
	Task<AbsenceTypeDto> CreateTypeAsync(AbsenceTypeDto request, CancellationToken cancellationToken = default);
	Task<AbsenceTypeDto> UpdateTypeAsync(Guid id, AbsenceTypeDto request, CancellationToken cancellationToken = default);
	Task DeleteTypeAsync(Guid id, CancellationToken cancellationToken = default);
	Task<PagedResult<AbsenceBalanceRowDto>> BalancesAsync(AbsenceBalanceQuery query, CancellationToken cancellationToken = default);
	Task<BulkOperationResultDto> BulkAllowanceAsync(BulkAllowanceRequest request, CancellationToken cancellationToken = default);
	Task<BulkOperationResultDto> CarryOverAsync(CarryOverRequest request, CancellationToken cancellationToken = default);
	Task<AbsenceBalanceRowDto> AdjustAsync(BalanceAdjustmentRequest request, CancellationToken cancellationToken = default);
	Task<IReadOnlyList<BalanceAdjustmentDto>> AdjustmentsAsync(Guid personId, Guid absenceTypeId, int year, CancellationToken cancellationToken = default);
}

public sealed class AbsenceConfigurationService(QuorumDbContext db, AbsenceBalanceCalculator calculator, IAuditLogger audit) : IAbsenceConfigurationService
{
	public async Task<AbsenceTypeDto> CreateTypeAsync(AbsenceTypeDto request, CancellationToken cancellationToken = default)
	{
		await EnsureUniqueNameAsync(request.Name, null, cancellationToken);
		var type = new AbsenceType();
		Apply(type, request);
		db.Add(type);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(AbsenceAuditActions.TypeCreated, nameof(AbsenceType), type.Id.ToString(), new { type.Name }, cancellationToken);
		return await GetTypeAsync(type.Id, cancellationToken);
	}

	public async Task<AbsenceTypeDto> UpdateTypeAsync(Guid id, AbsenceTypeDto request, CancellationToken cancellationToken = default)
	{
		var type = await db.Set<AbsenceType>().FirstOrDefaultAsync(t => t.Id == id, cancellationToken) ?? throw new NotFoundException("No se encontró el tipo de ausencia.");
		await EnsureUniqueNameAsync(request.Name, id, cancellationToken);
		Apply(type, request);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(AbsenceAuditActions.TypeUpdated, nameof(AbsenceType), type.Id.ToString(), request, cancellationToken);
		return await GetTypeAsync(type.Id, cancellationToken);
	}

	public async Task DeleteTypeAsync(Guid id, CancellationToken cancellationToken = default)
	{
		var type = await db.Set<AbsenceType>().FirstOrDefaultAsync(t => t.Id == id, cancellationToken) ?? throw new NotFoundException("No se encontró el tipo de ausencia.");
		var inUse = await db.Set<AbsenceRequest>().AnyAsync(r => r.AbsenceTypeId == id, cancellationToken)
			|| await db.Set<AbsenceBalance>().AnyAsync(b => b.AbsenceTypeId == id, cancellationToken);
		if (inUse)
			throw new QuorumException(ErrorCodes.Absences.TypeInUse, "El tipo tiene solicitudes o saldos: desactivalo en lugar de eliminarlo.");
		db.Remove(type);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(AbsenceAuditActions.TypeDeleted, nameof(AbsenceType), id.ToString(), new { type.Name }, cancellationToken);
	}

	public async Task<PagedResult<AbsenceBalanceRowDto>> BalancesAsync(AbsenceBalanceQuery query, CancellationToken cancellationToken = default)
	{
		var type = await FindTypeAsync(query.AbsenceTypeId, cancellationToken);
		// Active people plus anyone who already has a balance for that year (for example, someone who left).
		var people = db.Set<Person>().AsNoTracking()
			.Where(p => p.IsActive || db.Set<AbsenceBalance>().Any(b => b.PersonId == p.Id && b.AbsenceTypeId == type.Id && b.Year == query.Year));
		if (PagingExtensions.LikePattern(query.Search) is { } like)
			people = people.Where(p => EF.Functions.ILike(p.FirstName + " " + p.LastName, like) || EF.Functions.ILike(p.Email, like));
		var page = await people.OrderBy(p => p.LastName).ThenBy(p => p.FirstName)
			.Select(p => new { p.Id, Name = p.FirstName + " " + p.LastName })
			.ToPagedResultAsync(query, cancellationToken);
		var numbers = await calculator.ComputeAsync(type, query.Year, page.Items.Select(p => p.Id).ToList(), cancellationToken);
		var rows = page.Items.Select(p => ToRow(p.Id, p.Name, numbers[p.Id])).ToList();
		return new PagedResult<AbsenceBalanceRowDto>(rows, page.Total, page.Page, page.PageSize);
	}

	public async Task<BulkOperationResultDto> BulkAllowanceAsync(BulkAllowanceRequest request, CancellationToken cancellationToken = default)
	{
		var type = await FindTypeAsync(request.AbsenceTypeId, cancellationToken);
		var active = await db.Set<Person>().Where(p => p.IsActive).Select(p => p.Id).ToListAsync(cancellationToken);
		var existing = await db.Set<AbsenceBalance>().Where(b => b.AbsenceTypeId == type.Id && b.Year == request.Year && active.Contains(b.PersonId))
			.ToDictionaryAsync(b => b.PersonId, cancellationToken);
		int created = 0, updated = 0;
		foreach (var personId in active)
		{
			if (existing.TryGetValue(personId, out var balance))
			{
				if (!request.Overwrite || balance.AllowanceDays == request.AllowanceDays)
					continue;
				balance.AllowanceDays = request.AllowanceDays;
				updated++;
			}
			else
			{
				db.Add(new AbsenceBalance { PersonId = personId, AbsenceTypeId = type.Id, Year = request.Year, AllowanceDays = request.AllowanceDays });
				created++;
			}
		}
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(AbsenceAuditActions.AllowanceLoaded, nameof(AbsenceType), type.Id.ToString(),
			new { request.Year, request.AllowanceDays, request.Overwrite, created, updated }, cancellationToken);
		return new BulkOperationResultDto(created, updated);
	}

	public async Task<BulkOperationResultDto> CarryOverAsync(CarryOverRequest request, CancellationToken cancellationToken = default)
	{
		var type = await FindTypeAsync(request.AbsenceTypeId, cancellationToken);
		if (type.AnnualAllowanceDays is null && !await db.Set<AbsenceBalance>().AnyAsync(b => b.AbsenceTypeId == type.Id && b.Year == request.FromYear, cancellationToken))
			throw new QuorumException(ErrorCodes.Absences.TypeWithoutAllowance, "El tipo no tiene días asignados por año: no hay saldo para arrastrar.");

		var people = await db.Set<Person>()
			.Where(p => p.IsActive || db.Set<AbsenceBalance>().Any(b => b.PersonId == p.Id && b.AbsenceTypeId == type.Id && b.Year == request.FromYear))
			.Select(p => new { p.Id, p.IsActive }).ToListAsync(cancellationToken);
		var activeIds = people.Where(p => p.IsActive).Select(p => p.Id).ToList();
		var numbers = await calculator.ComputeAsync(type, request.FromYear, people.Select(p => p.Id).ToList(), cancellationToken);
		var nextYear = request.FromYear + 1;
		var next = await db.Set<AbsenceBalance>().Where(b => b.AbsenceTypeId == type.Id && b.Year == nextYear).ToDictionaryAsync(b => b.PersonId, cancellationToken);
		int created = 0, updated = 0;
		foreach (var personId in activeIds)
		{
			// Pending requests are not deducted: only what was actually taken (approved) counts when closing the year.
			var n = numbers[personId];
			var carry = AbsenceRules.CarryOver(n.Allowance + n.Carried + n.Adjustments - n.Approved, request.MaxDays);
			if (next.TryGetValue(personId, out var balance))
			{
				if (balance.CarriedOverDays == carry)
					continue;
				balance.CarriedOverDays = carry;
				updated++;
			}
			else
			{
				db.Add(new AbsenceBalance
				{
					PersonId = personId,
					AbsenceTypeId = type.Id,
					Year = nextYear,
					AllowanceDays = AbsenceBalanceCalculator.DefaultAllowance(type),
					CarriedOverDays = carry,
				});
				created++;
			}
		}
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(AbsenceAuditActions.YearClosed, nameof(AbsenceType), type.Id.ToString(), new { request.FromYear, request.MaxDays, created, updated }, cancellationToken);
		return new BulkOperationResultDto(created, updated);
	}

	public async Task<AbsenceBalanceRowDto> AdjustAsync(BalanceAdjustmentRequest request, CancellationToken cancellationToken = default)
	{
		var type = await FindTypeAsync(request.AbsenceTypeId, cancellationToken);
		var person = await db.Set<Person>().AsNoTracking().Where(p => p.Id == request.PersonId).Select(p => new { p.Id, Name = p.FirstName + " " + p.LastName })
			.FirstOrDefaultAsync(cancellationToken) ?? throw new NotFoundException("No se encontró la persona.");
		var balance = await db.Set<AbsenceBalance>().FirstOrDefaultAsync(b => b.PersonId == person.Id && b.AbsenceTypeId == type.Id && b.Year == request.Year, cancellationToken);
		if (balance is null)
		{
			balance = new AbsenceBalance { PersonId = person.Id, AbsenceTypeId = type.Id, Year = request.Year, AllowanceDays = AbsenceBalanceCalculator.DefaultAllowance(type) };
			db.Add(balance);
		}
		var note = request.Note.Trim();
		balance.AdjustmentDays += request.Days;
		balance.Notes = note.Length > 1000 ? note[..1000] : note;
		db.Add(new AbsenceBalanceAdjustment { AbsenceBalance = balance, Days = request.Days, Note = note });
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(AbsenceAuditActions.BalanceAdjusted, nameof(AbsenceBalance), balance.Id.ToString(), new { request.Days, note }, cancellationToken);
		var numbers = await calculator.ComputeAsync(type, request.Year, [person.Id], cancellationToken);
		return ToRow(person.Id, person.Name, numbers[person.Id]);
	}

	public async Task<IReadOnlyList<BalanceAdjustmentDto>> AdjustmentsAsync(Guid personId, Guid absenceTypeId, int year, CancellationToken cancellationToken = default)
	{
		var rows = await db.Set<AbsenceBalanceAdjustment>().AsNoTracking()
			.Where(a => a.AbsenceBalance.PersonId == personId && a.AbsenceBalance.AbsenceTypeId == absenceTypeId && a.AbsenceBalance.Year == year)
			.OrderByDescending(a => a.CreatedAt)
			.Select(a => new { a.Id, a.Days, a.Note, a.CreatedAt, a.CreatedBy })
			.ToListAsync(cancellationToken);
		var userIds = rows.Where(r => r.CreatedBy != null).Select(r => r.CreatedBy!.Value).Distinct().ToList();
		var users = await db.Set<User>().AsNoTracking().Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.DisplayName, cancellationToken);
		return rows.Select(r => new BalanceAdjustmentDto(r.Id, r.Days, r.Note, r.CreatedAt, r.CreatedBy is { } u ? users.GetValueOrDefault(u) : null)).ToList();
	}

	private static AbsenceBalanceRowDto ToRow(Guid personId, string name, BalanceNumbers n) =>
		new(n.BalanceId, personId, name, n.Allowance, n.Carried, n.Adjustments, n.Approved, n.Pending, n.Available, n.Notes);

	private static void Apply(AbsenceType type, AbsenceTypeDto request)
	{
		type.Name = request.Name.Trim();
		type.IsPaid = request.IsPaid;
		type.RequiresAttachment = request.RequiresAttachment;
		type.MaxConsecutiveDays = request.MaxConsecutiveDays;
		type.MaxDaysPerYear = request.MaxDaysPerYear;
		type.AnnualAllowanceDays = request.AnnualAllowanceDays;
		type.AllowanceStartsMonth = request.AllowanceStartsMonth;
		type.CountsWorkingDaysOnly = request.CountsWorkingDaysOnly;
		type.AllowHalfDay = request.AllowHalfDay;
		type.AllowPastDates = request.AllowPastDates;
		type.HelperMessage = string.IsNullOrWhiteSpace(request.HelperMessage) ? null : request.HelperMessage.Trim();
		type.Color = string.IsNullOrWhiteSpace(request.Color) ? null : request.Color.Trim();
		type.IsActive = request.IsActive;
	}

	private async Task EnsureUniqueNameAsync(string name, Guid? exceptId, CancellationToken cancellationToken)
	{
		var normalized = name.Trim().ToLower();
		if (await db.Set<AbsenceType>().AnyAsync(t => t.Name.ToLower() == normalized && t.Id != exceptId, cancellationToken))
			throw new QuorumException(ErrorCodes.Absences.TypeNameDuplicated, "Ya existe un tipo de ausencia con ese nombre.");
	}

	private async Task<AbsenceType> FindTypeAsync(Guid id, CancellationToken cancellationToken) =>
		await db.Set<AbsenceType>().AsNoTracking().FirstOrDefaultAsync(t => t.Id == id, cancellationToken)
		?? throw new NotFoundException("No se encontró el tipo de ausencia.");

	private Task<AbsenceTypeDto> GetTypeAsync(Guid id, CancellationToken cancellationToken) =>
		db.Set<AbsenceType>().AsNoTracking().Where(t => t.Id == id).Select(AbsenceRequestService.ToTypeDto).FirstAsync(cancellationToken);
}
