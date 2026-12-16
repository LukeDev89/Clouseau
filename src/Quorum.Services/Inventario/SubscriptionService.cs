using FluentValidation;
using Quorum.Contracts.Comun;
using Quorum.Contracts.Errores;
using Quorum.Contracts.Inventario;
using Quorum.Model.Inventario;
using Quorum.Model.Personas;
using Quorum.Services.Seguridad;

namespace Quorum.Services.Inventario;

/// <summary>Software subscriptions the company pays for, with their seats assigned to people and their renewal.</summary>
public interface ISubscriptionService
{
	Task<PagedResult<SubscriptionListItemDto>> ListAsync(SubscriptionQuery query, CancellationToken cancellationToken = default);
	Task<SubscriptionDto> GetAsync(Guid id, CancellationToken cancellationToken = default);
	Task<SubscriptionDto> CreateAsync(SaveSubscriptionRequest request, CancellationToken cancellationToken = default);
	Task<SubscriptionDto> UpdateAsync(Guid id, SaveSubscriptionRequest request, CancellationToken cancellationToken = default);
	Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
	Task<SubscriptionDto> RenewAsync(Guid id, CancellationToken cancellationToken = default);
	Task<SubscriptionDto> AssignSeatAsync(Guid id, AssignSeatRequest request, CancellationToken cancellationToken = default);
	Task<SubscriptionDto> ReleaseSeatAsync(Guid id, Guid seatId, ReleaseSeatRequest request, CancellationToken cancellationToken = default);
}

public sealed class SaveSubscriptionRequestValidator : AbstractValidator<SaveSubscriptionRequest>
{
	public SaveSubscriptionRequestValidator()
	{
		RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
		RuleFor(x => x.Vendor).MaximumLength(200);
		RuleFor(x => x.Seats).InclusiveBetween(1, 100_000);
		RuleFor(x => x.Cost).GreaterThanOrEqualTo(0);
		RuleFor(x => x.Currency).Must(Currencies.IsValid).WithMessage("Moneda inválida (código ISO de 3 letras).");
		RuleFor(x => x.BillingPeriod).IsInEnum();
		RuleFor(x => x.StartDate).NotEmpty();
		RuleFor(x => x.EndDate).GreaterThanOrEqualTo(x => x.StartDate).When(x => x.EndDate is not null)
			.WithMessage("La baja no puede ser anterior al inicio.");
		RuleFor(x => x.Notes).MaximumLength(2000);
	}
}

public sealed class AssignSeatRequestValidator : AbstractValidator<AssignSeatRequest>
{
	public AssignSeatRequestValidator() => RuleFor(x => x.PersonId).NotEmpty();
}

public sealed class SubscriptionService(QuorumDbContext db, IAuditLogger audit, TimeProvider clock) : ISubscriptionService
{
	private DateOnly Today => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

	public async Task<PagedResult<SubscriptionListItemDto>> ListAsync(SubscriptionQuery query, CancellationToken cancellationToken = default)
	{
		var today = Today;
		var subs = db.Set<SoftwareSubscription>().AsNoTracking();
		if (!query.IncludeEnded)
			subs = subs.Where(s => s.EndDate == null || s.EndDate >= today);
		if (query.RenewalSoon == true)
		{
			var limit = today.AddDays(InventoryRules.RenewalWarningDays);
			subs = subs.Where(s => (s.EndDate == null || s.EndDate >= today) && s.RenewalDate != null && s.RenewalDate <= limit);
		}
		if (query.PersonId is { } personId)
			subs = subs.Where(s => s.Assignments.Any(a => a.To == null && a.PersonId == personId));
		if (PagingExtensions.LikePattern(query.Search) is { } like)
			subs = subs.Where(s => EF.Functions.ILike(s.Name, like) || (s.Vendor != null && EF.Functions.ILike(s.Vendor, like)));
		subs = (query.Sort ?? string.Empty).ToLowerInvariant() switch
		{
			"renewaldate" => query.Desc ? subs.OrderByDescending(s => s.RenewalDate) : subs.OrderBy(s => s.RenewalDate == null).ThenBy(s => s.RenewalDate),
			"cost" => query.Desc ? subs.OrderByDescending(s => s.Cost) : subs.OrderBy(s => s.Cost),
			"vendor" => query.Desc ? subs.OrderByDescending(s => s.Vendor) : subs.OrderBy(s => s.Vendor),
			_ => query.Desc ? subs.OrderByDescending(s => s.Name) : subs.OrderBy(s => s.Name),
		};
		var page = await subs.Select(s => new Row(s.Id, s.Name, s.Vendor, s.Seats, s.Assignments.Count(a => a.To == null), s.Cost, s.Currency, s.BillingPeriod,
			s.StartDate, s.EndDate, s.RenewalDate)).ToPagedResultAsync(query, cancellationToken);
		return new PagedResult<SubscriptionListItemDto>(page.Items.Select(r => ToListItem(r, today)).ToList(), page.Total, page.Page, page.PageSize);
	}

	public async Task<SubscriptionDto> GetAsync(Guid id, CancellationToken cancellationToken = default)
	{
		var s = await db.Set<SoftwareSubscription>().AsNoTracking().Include(x => x.Assignments).ThenInclude(a => a.Person)
			.FirstOrDefaultAsync(x => x.Id == id, cancellationToken) ?? throw new NotFoundException("No se encontró la suscripción.");
		var item = ToListItem(new Row(s.Id, s.Name, s.Vendor, s.Seats, s.Assignments.Count(a => a.To == null), s.Cost, s.Currency, s.BillingPeriod,
			s.StartDate, s.EndDate, s.RenewalDate), Today);
		var seats = s.Assignments.OrderBy(a => a.To != null).ThenBy(a => a.Person.LastName).ThenByDescending(a => a.From)
			.Select(a => new SubscriptionSeatDto(a.Id, a.PersonId, a.Person.FullName, a.From, a.To)).ToList();
		return new SubscriptionDto(item.Id, item.Name, item.Vendor, item.Seats, item.UsedSeats, item.Cost, item.Currency, item.BillingPeriod, item.MonthlyCost,
			item.StartDate, item.EndDate, item.RenewalDate, item.DaysToRenewal, item.RenewalSoon, item.IsActive, s.Notes, seats);
	}

	public async Task<SubscriptionDto> CreateAsync(SaveSubscriptionRequest request, CancellationToken cancellationToken = default)
	{
		var subscription = new SoftwareSubscription();
		Apply(subscription, request);
		db.Add(subscription);
		await db.SaveChangesAsync(cancellationToken);
		return await GetAsync(subscription.Id, cancellationToken);
	}

	public async Task<SubscriptionDto> UpdateAsync(Guid id, SaveSubscriptionRequest request, CancellationToken cancellationToken = default)
	{
		var subscription = await db.Set<SoftwareSubscription>().Include(s => s.Assignments).FirstOrDefaultAsync(s => s.Id == id, cancellationToken)
			?? throw new NotFoundException("No se encontró la suscripción.");
		var used = subscription.Assignments.Count(a => a.To == null);
		if (request.Seats < used)
			throw new QuorumException(ErrorCodes.Inventory.SeatsBelowUsage, $"Hay {used} puestos asignados: liberá puestos antes de reducir la cantidad.", 409, used);
		if (request.RenewalDate != subscription.RenewalDate)
			subscription.RenewalNotifiedFor = null;
		Apply(subscription, request);
		await db.SaveChangesAsync(cancellationToken);
		return await GetAsync(id, cancellationToken);
	}

	public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
	{
		var subscription = await db.Set<SoftwareSubscription>().FirstOrDefaultAsync(s => s.Id == id, cancellationToken)
			?? throw new NotFoundException("No se encontró la suscripción.");
		if (await db.Set<SoftwareSubscriptionAssignment>().AnyAsync(a => a.SubscriptionId == id, cancellationToken))
			throw new QuorumException(ErrorCodes.Inventory.SubscriptionHasHistory, "La suscripción tuvo puestos asignados: cargá la fecha de baja en lugar de eliminarla.");
		db.Remove(subscription);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(InventoryAuditActions.SubscriptionDeleted, nameof(SoftwareSubscription), id.ToString(), new { subscription.Name }, cancellationToken);
	}

	public async Task<SubscriptionDto> RenewAsync(Guid id, CancellationToken cancellationToken = default)
	{
		var subscription = await db.Set<SoftwareSubscription>().FirstOrDefaultAsync(s => s.Id == id, cancellationToken)
			?? throw new NotFoundException("No se encontró la suscripción.");
		if (subscription.RenewalDate is not { } renewal)
			throw new QuorumException(ErrorCodes.Inventory.NoRenewalDate, "La suscripción no tiene fecha de renovación.");
		if (!SubscriptionRenewalRules.IsActive(subscription.EndDate, Today))
			throw new QuorumException(ErrorCodes.Inventory.SubscriptionEnded, "La suscripción está dada de baja.");
		subscription.RenewalDate = SubscriptionRenewalRules.Next(renewal, subscription.BillingPeriod);
		subscription.RenewalNotifiedFor = null;
		await db.SaveChangesAsync(cancellationToken);
		return await GetAsync(id, cancellationToken);
	}

	public async Task<SubscriptionDto> AssignSeatAsync(Guid id, AssignSeatRequest request, CancellationToken cancellationToken = default)
	{
		var subscription = await db.Set<SoftwareSubscription>().Include(s => s.Assignments).FirstOrDefaultAsync(s => s.Id == id, cancellationToken)
			?? throw new NotFoundException("No se encontró la suscripción.");
		if (!SubscriptionRenewalRules.IsActive(subscription.EndDate, Today))
			throw new QuorumException(ErrorCodes.Inventory.SubscriptionEnded, "La suscripción está dada de baja.");
		var person = await db.Set<Person>().AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.PersonId, cancellationToken)
			?? throw new NotFoundException("No se encontró la persona.");
		if (!person.IsActive)
			throw new QuorumException(ErrorCodes.Inventory.PersonInactive, "La persona está inactiva.", 400);
		var open = subscription.Assignments.Where(a => a.To == null).ToList();
		if (open.Any(a => a.PersonId == person.Id))
			throw new QuorumException(ErrorCodes.Inventory.SeatAlreadyAssigned, "La persona ya tiene un puesto de esta suscripción.");
		if (open.Count >= subscription.Seats)
			throw new QuorumException(ErrorCodes.Inventory.NoSeatsAvailable, "No quedan puestos libres en la suscripción.");
		db.Add(new SoftwareSubscriptionAssignment { SubscriptionId = id, PersonId = person.Id, From = request.From == default ? Today : request.From });
		await db.SaveChangesAsync(cancellationToken);
		return await GetAsync(id, cancellationToken);
	}

	public async Task<SubscriptionDto> ReleaseSeatAsync(Guid id, Guid seatId, ReleaseSeatRequest request, CancellationToken cancellationToken = default)
	{
		var seat = await db.Set<SoftwareSubscriptionAssignment>().FirstOrDefaultAsync(a => a.Id == seatId && a.SubscriptionId == id, cancellationToken)
			?? throw new NotFoundException("No se encontró el puesto.");
		if (seat.To is not null)
			return await GetAsync(id, cancellationToken);
		var to = request.To == default ? Today : request.To;
		if (to < seat.From)
			throw new ValidationRuleException("La liberación no puede ser anterior a la asignación.", ErrorCodes.Inventory.InvalidDate);
		seat.To = to;
		await db.SaveChangesAsync(cancellationToken);
		return await GetAsync(id, cancellationToken);
	}

	private sealed record Row(Guid Id, string Name, string? Vendor, int Seats, int UsedSeats, decimal Cost, string Currency, BillingPeriod BillingPeriod,
		DateOnly StartDate, DateOnly? EndDate, DateOnly? RenewalDate);

	private static SubscriptionListItemDto ToListItem(Row r, DateOnly today) => new(
		r.Id, r.Name, r.Vendor, r.Seats, r.UsedSeats, r.Cost, r.Currency, r.BillingPeriod.ToDto(),
		InventoryCostCalculator.NominalMonthlyCost(r.BillingPeriod, r.Cost), r.StartDate, r.EndDate, r.RenewalDate,
		SubscriptionRenewalRules.DaysToRenewal(r.RenewalDate, today), SubscriptionRenewalRules.IsRenewalSoon(r.RenewalDate, r.EndDate, today),
		SubscriptionRenewalRules.IsActive(r.EndDate, today));

	private static void Apply(SoftwareSubscription s, SaveSubscriptionRequest request)
	{
		s.Name = request.Name.Trim();
		s.Vendor = string.IsNullOrWhiteSpace(request.Vendor) ? null : request.Vendor.Trim();
		s.Seats = request.Seats;
		s.Cost = request.Cost;
		s.Currency = request.Currency.Trim().ToUpperInvariant();
		s.BillingPeriod = request.BillingPeriod.ToModel();
		s.StartDate = request.StartDate;
		s.EndDate = request.EndDate;
		s.RenewalDate = request.RenewalDate;
		s.Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
	}
}
