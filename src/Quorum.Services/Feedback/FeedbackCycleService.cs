using FluentValidation;
using Quorum.Contracts.Comun;
using Quorum.Contracts.Errores;
using Quorum.Contracts.Feedback;
using Quorum.Model.Feedback;
using Quorum.Model.Personas;
using Quorum.Model.Seguridad;
using Quorum.Services.Notificaciones;
using Quorum.Services.Seguridad;

namespace Quorum.Services.Feedback;

/// <summary>Feedback cycles: Draft, Open (reviews are generated) and Closed.</summary>
public interface IFeedbackCycleService
{
	Task<PagedResult<FeedbackCycleDto>> ListAsync(FeedbackCycleQuery query, CancellationToken cancellationToken = default);
	Task<FeedbackCycleDto> GetAsync(Guid id, CancellationToken cancellationToken = default);
	Task<FeedbackCycleDto> CreateAsync(SaveFeedbackCycleRequest request, CancellationToken cancellationToken = default);
	Task<FeedbackCycleDto> UpdateAsync(Guid id, SaveFeedbackCycleRequest request, CancellationToken cancellationToken = default);
	Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
	Task<OpenFeedbackCycleResult> OpenAsync(Guid id, CancellationToken cancellationToken = default);
	Task<FeedbackCycleDto> CloseAsync(Guid id, CancellationToken cancellationToken = default);
	Task<FeedbackCycleDto> ReopenAsync(Guid id, CancellationToken cancellationToken = default);
	Task<FeedbackReviewListItemDto> AddReviewAsync(Guid cycleId, AddFeedbackReviewRequest request, CancellationToken cancellationToken = default);
}

public sealed class SaveFeedbackCycleRequestValidator : AbstractValidator<SaveFeedbackCycleRequest>
{
	public SaveFeedbackCycleRequestValidator()
	{
		RuleFor(x => x.Name).NotEmpty().MaximumLength(150);
		RuleFor(x => x.StartDate).NotEmpty();
		RuleFor(x => x.EndDate).NotEmpty().GreaterThanOrEqualTo(x => x.StartDate).WithMessage("La fecha de fin no puede ser anterior a la de inicio.");
	}
}

public sealed class FeedbackCycleService(QuorumDbContext db, INotifier notifier, IAuditLogger audit, TimeProvider clock) : IFeedbackCycleService
{
	public async Task<PagedResult<FeedbackCycleDto>> ListAsync(FeedbackCycleQuery query, CancellationToken cancellationToken = default)
	{
		var cycles = db.Set<FeedbackCycle>().AsNoTracking();
		if (query.State is { } state)
		{
			var status = state.ToModel();
			cycles = cycles.Where(c => c.Status == status);
		}
		if (PagingExtensions.LikePattern(query.Search) is { } like)
			cycles = cycles.Where(c => EF.Functions.ILike(c.Name, like));
		cycles = (query.Sort ?? string.Empty).ToLowerInvariant() switch
		{
			"name" => query.Desc ? cycles.OrderByDescending(c => c.Name) : cycles.OrderBy(c => c.Name),
			_ => query.Desc || query.Sort is null ? cycles.OrderByDescending(c => c.StartDate).ThenBy(c => c.Name) : cycles.OrderBy(c => c.StartDate),
		};
		var page = await Project(cycles).ToPagedResultAsync(query, cancellationToken);
		return new PagedResult<FeedbackCycleDto>(page.Items.Select(ToDto).ToList(), page.Total, page.Page, page.PageSize);
	}

	public async Task<FeedbackCycleDto> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
		ToDto(await Project(db.Set<FeedbackCycle>().AsNoTracking().Where(c => c.Id == id)).FirstOrDefaultAsync(cancellationToken)
			?? throw new NotFoundException("No se encontró el ciclo."));

	public async Task<FeedbackCycleDto> CreateAsync(SaveFeedbackCycleRequest request, CancellationToken cancellationToken = default)
	{
		var cycle = new FeedbackCycle { Name = request.Name.Trim(), StartDate = request.StartDate, EndDate = request.EndDate, Status = FeedbackCycleStatus.Draft };
		db.Add(cycle);
		await db.SaveChangesAsync(cancellationToken);
		return await GetAsync(cycle.Id, cancellationToken);
	}

	public async Task<FeedbackCycleDto> UpdateAsync(Guid id, SaveFeedbackCycleRequest request, CancellationToken cancellationToken = default)
	{
		var cycle = await FindAsync(id, cancellationToken);
		if (cycle.Status == FeedbackCycleStatus.Closed)
			throw new QuorumException(ErrorCodes.Feedback.InvalidCycleState, "Un ciclo cerrado no se puede modificar.");
		cycle.Name = request.Name.Trim();
		cycle.StartDate = request.StartDate;
		cycle.EndDate = request.EndDate;
		await db.SaveChangesAsync(cancellationToken);
		return await GetAsync(id, cancellationToken);
	}

	public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
	{
		var cycle = await db.Set<FeedbackCycle>().Include(c => c.Reviews).FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
			?? throw new NotFoundException("No se encontró el ciclo.");
		if (cycle.Status != FeedbackCycleStatus.Draft || cycle.Reviews.Any(r => !FeedbackRules.IsDraft(r.Status)))
			throw new QuorumException(ErrorCodes.Feedback.InvalidCycleState, "Solo se puede eliminar un ciclo en borrador.");
		db.RemoveRange(cycle.Reviews);
		db.Remove(cycle);
		await db.SaveChangesAsync(cancellationToken);
	}

	public async Task<OpenFeedbackCycleResult> OpenAsync(Guid id, CancellationToken cancellationToken = default)
	{
		var cycle = await FindAsync(id, cancellationToken);
		if (!FeedbackRules.CanChangeCycle(cycle.Status, FeedbackCycleStatus.Open) || cycle.Status != FeedbackCycleStatus.Draft)
			throw new QuorumException(ErrorCodes.Feedback.InvalidCycleState, "Solo se puede abrir un ciclo en borrador.");
		if (!await db.Set<FeedbackCriterion>().AnyAsync(c => c.IsActive, cancellationToken))
			throw new QuorumException(ErrorCodes.Feedback.NoActiveCriteria, "Configurá al menos un criterio activo antes de abrir el ciclo.");

		var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
		var people = await db.Set<Person>().AsNoTracking()
			.Select(p => new { p.Id, p.ManagerId, Active = p.IsActive && (p.TerminationDate == null || p.TerminationDate >= today), Name = p.FirstName + " " + p.LastName })
			.ToListAsync(cancellationToken);
		var reviewed = (await db.Set<FeedbackReview>().Where(r => r.CycleId == id).Select(r => r.PersonId).ToListAsync(cancellationToken)).ToHashSet();
		var (toCreate, without) = FeedbackRules.PlanReviews(people.Select(p => new FeedbackRules.Candidate(p.Id, p.ManagerId, p.Active)).ToList(), reviewed);

		foreach (var (personId, reviewerId) in toCreate)
			db.Add(new FeedbackReview { CycleId = id, PersonId = personId, ReviewerPersonId = reviewerId, Status = FeedbackReviewStatus.Pending });
		cycle.Status = FeedbackCycleStatus.Open;
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(FeedbackAuditActions.CycleOpened, nameof(FeedbackCycle), id.ToString(), new { cycle.Name, created = toCreate.Count }, cancellationToken);

		// Every reviewer of the cycle gets a notification with how many reviews are waiting.
		var perReviewer = await db.Set<FeedbackReview>().AsNoTracking().Where(r => r.CycleId == id && r.Status == FeedbackReviewStatus.Pending)
			.GroupBy(r => r.ReviewerPersonId).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(cancellationToken);
		var users = await db.Set<User>().AsNoTracking().Where(u => u.IsActive && u.PersonId != null && perReviewer.Select(r => r.Key).Contains(u.PersonId.Value))
			.Select(u => new { u.Id, PersonId = u.PersonId!.Value }).ToListAsync(cancellationToken);
		foreach (var group in perReviewer)
		{
			var ids = users.Where(u => u.PersonId == group.Key).Select(u => u.Id).ToList();
			await notifier.NotifyAsync(ids, new NotificationMessage(FeedbackNotificationKinds.CycleOpened,
				$"Se abrió el ciclo de feedback {cycle.Name}",
				group.Count == 1 ? "Tenés 1 evaluación para completar." : $"Tenés {group.Count} evaluaciones para completar.",
				"/feedback"), cancellationToken);
		}

		var names = people.Where(p => without.Contains(p.Id)).OrderBy(p => p.Name).Select(p => new LookupItem(p.Id, p.Name)).ToList();
		return new OpenFeedbackCycleResult(await GetAsync(id, cancellationToken), toCreate.Count, names);
	}

	public Task<FeedbackCycleDto> CloseAsync(Guid id, CancellationToken cancellationToken = default) =>
		ChangeAsync(id, FeedbackCycleStatus.Open, FeedbackCycleStatus.Closed, FeedbackAuditActions.CycleClosed, "Solo se puede cerrar un ciclo abierto.", cancellationToken);

	public Task<FeedbackCycleDto> ReopenAsync(Guid id, CancellationToken cancellationToken = default) =>
		ChangeAsync(id, FeedbackCycleStatus.Closed, FeedbackCycleStatus.Open, FeedbackAuditActions.CycleReopened, "Solo se puede reabrir un ciclo cerrado.", cancellationToken);

	public async Task<FeedbackReviewListItemDto> AddReviewAsync(Guid cycleId, AddFeedbackReviewRequest request, CancellationToken cancellationToken = default)
	{
		var cycle = await FindAsync(cycleId, cancellationToken);
		if (cycle.Status == FeedbackCycleStatus.Closed)
			throw new QuorumException(ErrorCodes.Feedback.InvalidCycleState, "El ciclo está cerrado.");
		if (request.PersonId == request.ReviewerPersonId)
			throw new QuorumException(ErrorCodes.Feedback.SelfReview, "El evaluador no puede ser la misma persona evaluada.", 400);
		var found = await db.Set<Person>().CountAsync(p => (p.Id == request.PersonId || p.Id == request.ReviewerPersonId) && p.IsActive, cancellationToken);
		if (found != 2)
			throw new NotFoundException("No se encontró la persona o el evaluador (o están inactivos).");
		if (await db.Set<FeedbackReview>().AnyAsync(r => r.CycleId == cycleId && r.PersonId == request.PersonId && r.ReviewerPersonId == request.ReviewerPersonId, cancellationToken))
			throw new QuorumException(ErrorCodes.Feedback.DuplicateReview, "Esa persona ya tiene una evaluación con ese evaluador en el ciclo.");
		var review = new FeedbackReview { CycleId = cycleId, PersonId = request.PersonId, ReviewerPersonId = request.ReviewerPersonId, Status = FeedbackReviewStatus.Pending };
		db.Add(review);
		await db.SaveChangesAsync(cancellationToken);
		return await db.Set<FeedbackReview>().AsNoTracking().Where(r => r.Id == review.Id)
			.Select(r => new FeedbackReviewListItemDto(r.Id, r.CycleId, r.Cycle.Name, (FeedbackCycleState)(int)r.Cycle.Status, r.PersonId,
				r.Person.FirstName + " " + r.Person.LastName, r.ReviewerPersonId, r.ReviewerPerson.FirstName + " " + r.ReviewerPerson.LastName,
				FeedbackReviewState.Pending, null, null, null))
			.FirstAsync(cancellationToken);
	}

	private async Task<FeedbackCycleDto> ChangeAsync(Guid id, FeedbackCycleStatus from, FeedbackCycleStatus to, string action, string error, CancellationToken cancellationToken)
	{
		var cycle = await FindAsync(id, cancellationToken);
		if (cycle.Status != from || !FeedbackRules.CanChangeCycle(from, to))
			throw new QuorumException(ErrorCodes.Feedback.InvalidCycleState, error);
		cycle.Status = to;
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(action, nameof(FeedbackCycle), id.ToString(), new { cycle.Name }, cancellationToken);
		return await GetAsync(id, cancellationToken);
	}

	private async Task<FeedbackCycle> FindAsync(Guid id, CancellationToken cancellationToken) =>
		await db.Set<FeedbackCycle>().FirstOrDefaultAsync(c => c.Id == id, cancellationToken) ?? throw new NotFoundException("No se encontró el ciclo.");

	private sealed record CycleRow(Guid Id, string Name, DateOnly StartDate, DateOnly EndDate, FeedbackCycleStatus Status, int Reviews, int Shared, int Acknowledged);

	private static IQueryable<CycleRow> Project(IQueryable<FeedbackCycle> cycles) => cycles.Select(c => new CycleRow(
		c.Id, c.Name, c.StartDate, c.EndDate, c.Status, c.Reviews.Count,
		c.Reviews.Count(r => r.Status == FeedbackReviewStatus.Shared || r.Status == FeedbackReviewStatus.Acknowledged),
		c.Reviews.Count(r => r.Status == FeedbackReviewStatus.Acknowledged)));

	private static FeedbackCycleDto ToDto(CycleRow c) => new(c.Id, c.Name, c.StartDate, c.EndDate, c.Status.ToState(), c.Reviews, c.Shared, c.Acknowledged);
}
