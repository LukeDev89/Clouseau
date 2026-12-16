using FluentValidation;
using Quorum.Contracts.Comun;
using Quorum.Contracts.Errores;
using Quorum.Contracts.Feedback;
using Quorum.Contracts.Seguridad;
using Quorum.Model.Feedback;
using Quorum.Model.Personas;
using Quorum.Model.Seguridad;
using Quorum.Services.Notificaciones;
using Quorum.Services.Seguridad;

namespace Quorum.Services.Feedback;

/// <summary>Reviews: list with visibility, edit by the reviewer, share, acknowledge, comment thread, reassignment and per person history.</summary>
public interface IFeedbackReviewService
{
	Task<FeedbackSummaryDto> SummaryAsync(CancellationToken cancellationToken = default);
	Task<PagedResult<FeedbackReviewListItemDto>> ListAsync(FeedbackReviewQuery query, CancellationToken cancellationToken = default);
	Task<FeedbackReviewDto> GetAsync(Guid id, CancellationToken cancellationToken = default);
	Task<FeedbackReviewDto> SaveAsync(Guid id, SaveFeedbackReviewRequest request, CancellationToken cancellationToken = default);
	Task<FeedbackReviewDto> ShareAsync(Guid id, CancellationToken cancellationToken = default);
	Task<FeedbackReviewDto> AcknowledgeAsync(Guid id, CancellationToken cancellationToken = default);
	Task<FeedbackCommentDto> AddCommentAsync(Guid id, AddFeedbackCommentRequest request, CancellationToken cancellationToken = default);
	Task<FeedbackReviewDto> ReassignAsync(Guid id, ReassignFeedbackReviewRequest request, CancellationToken cancellationToken = default);
	Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
	Task<FeedbackHistoryDto> HistoryAsync(Guid personId, CancellationToken cancellationToken = default);
}

public sealed class SaveFeedbackReviewRequestValidator : AbstractValidator<SaveFeedbackReviewRequest>
{
	public SaveFeedbackReviewRequestValidator()
	{
		RuleForEach(x => x.Scores).ChildRules(s =>
		{
			s.RuleFor(x => x.CriterionId).NotEmpty();
			s.RuleFor(x => x.Rating).InclusiveBetween(FeedbackRatings.Min, FeedbackRatings.Max).When(x => x.Rating is not null);
			s.RuleFor(x => x.Comment).MaximumLength(2000);
		});
		RuleFor(x => x.Scores).Must(s => s.Select(x => x.CriterionId).Distinct().Count() == s.Count).WithMessage("Hay criterios repetidos.");
		RuleFor(x => x.Strengths).MaximumLength(4000);
		RuleFor(x => x.Improvements).MaximumLength(4000);
		RuleFor(x => x.Goals).MaximumLength(4000);
	}
}

public sealed class AddFeedbackCommentRequestValidator : AbstractValidator<AddFeedbackCommentRequest>
{
	public AddFeedbackCommentRequestValidator() => RuleFor(x => x.Body).NotEmpty().MaximumLength(4000);
}

public sealed class FeedbackReviewService(
	QuorumDbContext db,
	ICurrentUser currentUser,
	IVisibilityService visibility,
	INotifier notifier,
	IAuditLogger audit,
	TimeProvider clock) : IFeedbackReviewService
{
	private bool SeesAll => currentUser.IsAdministrator || currentUser.HasPermission(QuorumPermissions.Feedback.Configurar);

	public async Task<FeedbackSummaryDto> SummaryAsync(CancellationToken cancellationToken = default)
	{
		var me = currentUser.PersonId;
		var reviews = db.Set<FeedbackReview>().AsNoTracking();
		var pending = me is null ? 0 : await reviews.CountAsync(r => r.ReviewerPersonId == me && r.Cycle.Status == FeedbackCycleStatus.Open
			&& (r.Status == FeedbackReviewStatus.Pending || r.Status == FeedbackReviewStatus.InProgress), cancellationToken);
		var toAck = me is null ? 0 : await reviews.CountAsync(r => r.PersonId == me && r.Status == FeedbackReviewStatus.Shared, cancellationToken);
		var current = await db.Set<FeedbackCycle>().AsNoTracking().Where(c => c.Status == FeedbackCycleStatus.Open)
			.OrderByDescending(c => c.StartDate)
			.Select(c => new FeedbackCycleDto(c.Id, c.Name, c.StartDate, c.EndDate, FeedbackCycleState.Open, c.Reviews.Count,
				c.Reviews.Count(r => r.Status == FeedbackReviewStatus.Shared || r.Status == FeedbackReviewStatus.Acknowledged),
				c.Reviews.Count(r => r.Status == FeedbackReviewStatus.Acknowledged)))
			.FirstOrDefaultAsync(cancellationToken);
		return new FeedbackSummaryDto(pending, toAck, current);
	}

	public async Task<PagedResult<FeedbackReviewListItemDto>> ListAsync(FeedbackReviewQuery query, CancellationToken cancellationToken = default)
	{
		var reviews = await VisibleAsync(query.Scope, cancellationToken);
		if (query.CycleId is { } cycleId)
			reviews = reviews.Where(r => r.CycleId == cycleId);
		if (query.PersonId is { } personId)
			reviews = reviews.Where(r => r.PersonId == personId);
		if (query.State is { } state)
		{
			var status = state.ToModel();
			reviews = reviews.Where(r => r.Status == status);
		}
		if (PagingExtensions.LikePattern(query.Search) is { } like)
			reviews = reviews.Where(r => EF.Functions.ILike(r.Person.FirstName + " " + r.Person.LastName, like)
				|| EF.Functions.ILike(r.ReviewerPerson.FirstName + " " + r.ReviewerPerson.LastName, like)
				|| EF.Functions.ILike(r.Cycle.Name, like));
		reviews = (query.Sort ?? string.Empty).ToLowerInvariant() switch
		{
			"person" or "personname" => query.Desc ? reviews.OrderByDescending(r => r.Person.LastName).ThenByDescending(r => r.Person.FirstName) : reviews.OrderBy(r => r.Person.LastName).ThenBy(r => r.Person.FirstName),
			"reviewer" or "reviewername" => query.Desc ? reviews.OrderByDescending(r => r.ReviewerPerson.LastName) : reviews.OrderBy(r => r.ReviewerPerson.LastName),
			"state" => query.Desc ? reviews.OrderByDescending(r => r.Status) : reviews.OrderBy(r => r.Status),
			_ => reviews.OrderByDescending(r => r.Cycle.StartDate).ThenBy(r => r.Person.LastName).ThenBy(r => r.Person.FirstName),
		};

		var page = await reviews.Select(r => new ReviewRow(
				r.Id, r.CycleId, r.Cycle.Name, r.Cycle.Status, r.PersonId, r.Person.FirstName + " " + r.Person.LastName,
				r.ReviewerPersonId, r.ReviewerPerson.FirstName + " " + r.ReviewerPerson.LastName, r.Status, r.SharedAt, r.AcknowledgedAt,
				r.Scores.Select(s => s.Rating).ToList()))
			.ToPagedResultAsync(query, cancellationToken);

		// The person evaluated only sees the average of shared reviews (draft scores are the reviewer's work in progress).
		var me = currentUser.PersonId;
		var items = page.Items.Select(r => new FeedbackReviewListItemDto(
			r.Id, r.CycleId, r.CycleName, r.CycleStatus.ToState(), r.PersonId, r.PersonName, r.ReviewerPersonId, r.ReviewerName, r.Status.ToState(),
			r.PersonId == me && !FeedbackRules.IsShared(r.Status) ? null : FeedbackRules.Average(r.Ratings.Select(x => (int)x)),
			r.SharedAt, r.AcknowledgedAt)).ToList();
		return new PagedResult<FeedbackReviewListItemDto>(items, page.Total, page.Page, page.PageSize);
	}

	public async Task<FeedbackReviewDto> GetAsync(Guid id, CancellationToken cancellationToken = default)
	{
		var review = await LoadAsync(id, tracking: false, cancellationToken);
		var access = await AccessAsync(review, cancellationToken);
		if (!FeedbackRules.CanSee(access, review.Status))
			throw new NotFoundException("No se encontró la evaluación.");
		return await ToDtoAsync(review, access, cancellationToken);
	}

	public async Task<FeedbackReviewDto> SaveAsync(Guid id, SaveFeedbackReviewRequest request, CancellationToken cancellationToken = default)
	{
		var review = await LoadAsync(id, tracking: true, cancellationToken);
		var access = await EnsureVisibleAsync(review, cancellationToken);
		if (!FeedbackRules.Permissions(access, review.Cycle.Status, review.Status).Edit)
			throw NotEditable(review, access);

		var criteria = await db.Set<FeedbackCriterion>().AsNoTracking().Select(c => new { c.Id, c.IsActive }).ToDictionaryAsync(c => c.Id, c => c.IsActive, cancellationToken);
		foreach (var score in request.Scores)
		{
			var existing = review.Scores.FirstOrDefault(s => s.CriterionId == score.CriterionId);
			if (!criteria.TryGetValue(score.CriterionId, out var active) || (!active && existing is null))
				throw new ValidationRuleException("Hay un criterio inexistente o inactivo.", ErrorCodes.Feedback.InvalidCriterion);
			if (score.Rating is not { } rating)
			{
				if (existing is not null)
					db.Remove(existing);
				continue;
			}
			if (existing is null)
			{
				existing = new FeedbackScore { ReviewId = review.Id, CriterionId = score.CriterionId };
				db.Add(existing);
			}
			existing.Rating = (FeedbackRating)rating;
			existing.Comment = Clean(score.Comment);
		}
		review.Strengths = Clean(request.Strengths);
		review.Improvements = Clean(request.Improvements);
		review.Goals = Clean(request.Goals);
		review.Status = FeedbackReviewStatus.InProgress;
		await db.SaveChangesAsync(cancellationToken);
		return await GetAsync(id, cancellationToken);
	}

	public async Task<FeedbackReviewDto> ShareAsync(Guid id, CancellationToken cancellationToken = default)
	{
		var review = await LoadAsync(id, tracking: true, cancellationToken);
		var access = await EnsureVisibleAsync(review, cancellationToken);
		if (!FeedbackRules.Permissions(access, review.Cycle.Status, review.Status).Share)
			throw NotEditable(review, access);

		var active = await db.Set<FeedbackCriterion>().AsNoTracking().Where(c => c.IsActive).Select(c => c.Id).ToListAsync(cancellationToken);
		var missing = FeedbackRules.MissingCriteria(active, review.Scores.Select(s => s.CriterionId));
		if (missing.Count > 0)
			throw new QuorumException(ErrorCodes.Feedback.IncompleteReview, $"Faltan calificar {missing.Count} criterio(s) para poder compartir la evaluación.", 409, missing.Count);

		review.Status = FeedbackReviewStatus.Shared;
		review.SharedAt = clock.GetUtcNow();
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(FeedbackAuditActions.ReviewShared, nameof(FeedbackReview), id.ToString(), new { review.PersonId, review.CycleId }, cancellationToken);
		await NotifyPeopleAsync([review.PersonId], new NotificationMessage(FeedbackNotificationKinds.ReviewShared,
			$"Tu evaluación de {review.Cycle.Name} está disponible", $"{review.ReviewerPerson.FullName} compartió tu feedback.", Link(id)), cancellationToken);
		return await GetAsync(id, cancellationToken);
	}

	public async Task<FeedbackReviewDto> AcknowledgeAsync(Guid id, CancellationToken cancellationToken = default)
	{
		var review = await LoadAsync(id, tracking: true, cancellationToken);
		var access = await EnsureVisibleAsync(review, cancellationToken);
		if (!access.IsSubject)
			throw new ForbiddenException("Solo la persona evaluada puede dar el acuse de recibo.");
		if (review.Status != FeedbackReviewStatus.Shared)
			throw new QuorumException(ErrorCodes.Feedback.NotShared, "La evaluación no está compartida o ya tiene acuse de recibo.");
		review.Status = FeedbackReviewStatus.Acknowledged;
		review.AcknowledgedAt = clock.GetUtcNow();
		await db.SaveChangesAsync(cancellationToken);
		await NotifyPeopleAsync([review.ReviewerPersonId], new NotificationMessage(FeedbackNotificationKinds.ReviewAcknowledged,
			$"{review.Person.FullName} recibió su evaluación", review.Cycle.Name, Link(id)), cancellationToken);
		return await GetAsync(id, cancellationToken);
	}

	public async Task<FeedbackCommentDto> AddCommentAsync(Guid id, AddFeedbackCommentRequest request, CancellationToken cancellationToken = default)
	{
		var review = await LoadAsync(id, tracking: true, cancellationToken);
		var access = await EnsureVisibleAsync(review, cancellationToken);
		if (!FeedbackRules.Permissions(access, review.Cycle.Status, review.Status).Comment || currentUser.UserId is not { } userId)
			throw new ForbiddenException("No podés comentar esta evaluación.");
		var comment = new FeedbackComment { ReviewId = id, AuthorUserId = userId, Body = request.Body.Trim() };
		db.Add(comment);
		await db.SaveChangesAsync(cancellationToken);

		// The other side of the conversation: the person evaluated only once the review is shared.
		var recipients = new List<Guid>();
		if (!access.IsReviewer)
			recipients.Add(review.ReviewerPersonId);
		if (!access.IsSubject && FeedbackRules.IsShared(review.Status))
			recipients.Add(review.PersonId);
		var author = await db.Set<User>().AsNoTracking().Where(u => u.Id == userId).Select(u => u.DisplayName).FirstAsync(cancellationToken);
		await NotifyPeopleAsync(recipients, new NotificationMessage(FeedbackNotificationKinds.Comment,
			$"{author} comentó la evaluación de {review.Person.FullName}", Excerpt(comment.Body), Link(id)), cancellationToken);
		return new FeedbackCommentDto(comment.Id, userId, author, comment.Body, comment.CreatedAt, true);
	}

	public async Task<FeedbackReviewDto> ReassignAsync(Guid id, ReassignFeedbackReviewRequest request, CancellationToken cancellationToken = default)
	{
		var review = await LoadAsync(id, tracking: true, cancellationToken);
		var access = await EnsureVisibleAsync(review, cancellationToken);
		if (!FeedbackRules.Permissions(access, review.Cycle.Status, review.Status).Reassign)
		{
			if (!access.CanConfigure && !access.IsAdministrator)
				throw new ForbiddenException("No tenés permiso para cambiar el evaluador.");
			throw new QuorumException(ErrorCodes.Feedback.ReviewNotEditable, "La evaluación ya se compartió o el ciclo está cerrado.");
		}
		if (request.ReviewerPersonId == review.PersonId)
			throw new QuorumException(ErrorCodes.Feedback.SelfReview, "El evaluador no puede ser la misma persona evaluada.", 400);
		if (!await db.Set<Person>().AnyAsync(p => p.Id == request.ReviewerPersonId && p.IsActive, cancellationToken))
			throw new NotFoundException("No se encontró el evaluador o está inactivo.");
		if (await db.Set<FeedbackReview>().AnyAsync(r => r.Id != id && r.CycleId == review.CycleId && r.PersonId == review.PersonId && r.ReviewerPersonId == request.ReviewerPersonId, cancellationToken))
			throw new QuorumException(ErrorCodes.Feedback.DuplicateReview, "Esa persona ya tiene una evaluación con ese evaluador en el ciclo.");
		var previous = review.ReviewerPersonId;
		review.ReviewerPersonId = request.ReviewerPersonId;
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(FeedbackAuditActions.ReviewReassigned, nameof(FeedbackReview), id.ToString(), new { previous, request.ReviewerPersonId }, cancellationToken);
		if (review.Cycle.Status == FeedbackCycleStatus.Open)
			await NotifyPeopleAsync([request.ReviewerPersonId], new NotificationMessage(FeedbackNotificationKinds.CycleOpened,
				$"Tenés que evaluar a {review.Person.FullName}", review.Cycle.Name, Link(id)), cancellationToken);
		return await GetAsync(id, cancellationToken);
	}

	public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
	{
		var review = await db.Set<FeedbackReview>().FirstOrDefaultAsync(r => r.Id == id, cancellationToken) ?? throw new NotFoundException("No se encontró la evaluación.");
		if (!FeedbackRules.IsDraft(review.Status))
			throw new QuorumException(ErrorCodes.Feedback.ReviewNotEditable, "No se puede eliminar una evaluación ya compartida.");
		db.Remove(review);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(FeedbackAuditActions.ReviewDeleted, nameof(FeedbackReview), id.ToString(), new { review.PersonId, review.CycleId }, cancellationToken);
	}

	public async Task<FeedbackHistoryDto> HistoryAsync(Guid personId, CancellationToken cancellationToken = default)
	{
		var person = await db.Set<Person>().AsNoTracking().Where(p => p.Id == personId).Select(p => new { p.Id, Name = p.FirstName + " " + p.LastName })
			.FirstOrDefaultAsync(cancellationToken) ?? throw new NotFoundException("No se encontró la persona.");
		var scope = await visibility.GetScopeAsync(cancellationToken);
		var reviews = await (await VisibleAsync(FeedbackReviewScope.Visible, cancellationToken)).Where(r => r.PersonId == personId)
			.OrderBy(r => r.Cycle.StartDate).ThenBy(r => r.CreatedAt)
			.Select(r => new
			{
				r.Id, r.CycleId, CycleName = r.Cycle.Name, r.Cycle.StartDate, r.Cycle.EndDate, r.Status,
				Reviewer = r.ReviewerPerson.FirstName + " " + r.ReviewerPerson.LastName,
				Scores = r.Scores.Select(s => new { s.Rating, s.Criterion.CategoryId, Category = s.Criterion.Category.Name, CategoryOrder = s.Criterion.Category.Order }).ToList(),
			})
			.ToListAsync(cancellationToken);
		if (reviews.Count == 0 && !SeesAll && !scope.Includes(personId))
			throw new ForbiddenException("No podés ver el feedback de esta persona.");

		var me = currentUser.PersonId;
		var items = reviews
			// The person evaluated never sees drafts, even in the history.
			.Where(r => personId != me || FeedbackRules.IsShared(r.Status))
			.Select(r => new FeedbackHistoryItemDto(
				r.Id, r.CycleId, r.CycleName, r.StartDate, r.EndDate, r.Status.ToState(), r.Reviewer,
				FeedbackRules.Average(r.Scores.Select(s => (int)s.Rating)),
				r.Scores.GroupBy(s => new { s.CategoryId, s.Category, s.CategoryOrder }).OrderBy(g => g.Key.CategoryOrder).ThenBy(g => g.Key.Category)
					.Select(g => new FeedbackCategoryAverageDto(g.Key.CategoryId, g.Key.Category, FeedbackRules.Average(g.Select(s => (int)s.Rating)))).ToList()))
			.ToList();
		return new FeedbackHistoryDto(person.Id, person.Name, items);
	}

	// ---- helpers ----

	private sealed record ReviewRow(
		Guid Id, Guid CycleId, string CycleName, FeedbackCycleStatus CycleStatus, Guid PersonId, string PersonName, Guid ReviewerPersonId,
		string ReviewerName, FeedbackReviewStatus Status, DateTimeOffset? SharedAt, DateTimeOffset? AcknowledgedAt, List<FeedbackRating> Ratings);

	/// <summary>Reviews the current user can see, by scope (the rule of <see cref="FeedbackRules.CanSee"/> as a query).</summary>
	private async Task<IQueryable<FeedbackReview>> VisibleAsync(FeedbackReviewScope scope, CancellationToken cancellationToken)
	{
		var reviews = db.Set<FeedbackReview>().AsNoTracking();
		var me = currentUser.PersonId;
		switch (scope)
		{
			case FeedbackReviewScope.AboutMe:
				return reviews.Where(r => r.PersonId == me && (r.Status == FeedbackReviewStatus.Shared || r.Status == FeedbackReviewStatus.Acknowledged));
			case FeedbackReviewScope.ToReview:
				return reviews.Where(r => r.ReviewerPersonId == me);
		}
		if (SeesAll)
			return reviews;
		var team = currentUser.HasPermission(QuorumPermissions.Feedback.Evaluar)
			? (await visibility.GetScopeAsync(cancellationToken)).Team.ToList()
			: [];
		return reviews.Where(r => r.ReviewerPersonId == me
			|| (r.PersonId == me && (r.Status == FeedbackReviewStatus.Shared || r.Status == FeedbackReviewStatus.Acknowledged))
			|| team.Contains(r.PersonId));
	}

	private async Task<FeedbackReviewAccess> AccessAsync(FeedbackReview review, CancellationToken cancellationToken)
	{
		var me = currentUser.PersonId;
		var isTeam = false;
		if (currentUser.HasPermission(QuorumPermissions.Feedback.Evaluar) && me is not null && review.PersonId != me)
			isTeam = (await visibility.GetScopeAsync(cancellationToken)).IncludesInTeam(review.PersonId);
		return new FeedbackReviewAccess(
			currentUser.IsAdministrator,
			currentUser.HasPermission(QuorumPermissions.Feedback.Configurar),
			me is not null && review.ReviewerPersonId == me,
			me is not null && review.PersonId == me,
			isTeam);
	}

	private async Task<FeedbackReviewAccess> EnsureVisibleAsync(FeedbackReview review, CancellationToken cancellationToken)
	{
		var access = await AccessAsync(review, cancellationToken);
		if (!FeedbackRules.CanSee(access, review.Status))
			throw new NotFoundException("No se encontró la evaluación.");
		return access;
	}

	private static QuorumException NotEditable(FeedbackReview review, FeedbackReviewAccess access)
	{
		if (!access.IsReviewer && !access.IsAdministrator)
			return new ForbiddenException("Solo el evaluador asignado puede completar la evaluación.");
		if (review.Cycle.Status != FeedbackCycleStatus.Open)
			return new QuorumException(ErrorCodes.Feedback.CycleNotOpen, "El ciclo no está abierto.");
		return new QuorumException(ErrorCodes.Feedback.ReviewNotEditable, "La evaluación ya se compartió y no se puede modificar.");
	}

	private async Task<FeedbackReview> LoadAsync(Guid id, bool tracking, CancellationToken cancellationToken)
	{
		var query = db.Set<FeedbackReview>().Include(r => r.Cycle).Include(r => r.Person).Include(r => r.ReviewerPerson)
			.Include(r => r.Scores).Include(r => r.Comments).ThenInclude(c => c.AuthorUser).AsSplitQuery();
		if (!tracking)
			query = query.AsNoTracking();
		return await query.FirstOrDefaultAsync(r => r.Id == id, cancellationToken) ?? throw new NotFoundException("No se encontró la evaluación.");
	}

	private async Task<FeedbackReviewDto> ToDtoAsync(FeedbackReview review, FeedbackReviewAccess access, CancellationToken cancellationToken)
	{
		var scored = review.Scores.Select(s => s.CriterionId).ToList();
		var categories = await db.Set<FeedbackCategory>().AsNoTracking()
			.Include(c => c.Criteria.Where(x => x.IsActive || scored.Contains(x.Id)))
			.OrderBy(c => c.Order).ThenBy(c => c.Name).ToListAsync(cancellationToken);
		var scores = review.Scores.ToDictionary(s => s.CriterionId);
		var groups = categories.Where(c => c.Criteria.Count > 0).Select(c =>
		{
			var criteria = c.Criteria.OrderBy(x => x.Order).ThenBy(x => x.Name).Select(x => new FeedbackScoreDto(
				x.Id, x.Name, x.Description, scores.TryGetValue(x.Id, out var s) ? (int)s.Rating : null, scores.TryGetValue(x.Id, out var s2) ? s2.Comment : null)).ToList();
			return new FeedbackReviewCategoryDto(c.Id, c.Name, FeedbackRules.Average(criteria.Where(x => x.Rating is not null).Select(x => x.Rating!.Value)), criteria);
		}).ToList();
		var me = currentUser.UserId;
		var comments = review.Comments.OrderBy(c => c.CreatedAt)
			.Select(c => new FeedbackCommentDto(c.Id, c.AuthorUserId, c.AuthorUser.DisplayName, c.Body, c.CreatedAt, c.AuthorUserId == me)).ToList();
		return new FeedbackReviewDto(
			review.Id, review.CycleId, review.Cycle.Name, review.Cycle.Status.ToState(), review.Cycle.StartDate, review.Cycle.EndDate,
			review.PersonId, review.Person.FullName, review.ReviewerPersonId, review.ReviewerPerson.FullName, review.Status.ToState(),
			review.Strengths, review.Improvements, review.Goals, FeedbackRules.Average(review.Scores.Select(s => (int)s.Rating)),
			review.SharedAt, review.AcknowledgedAt, groups, comments, FeedbackRules.Permissions(access, review.Cycle.Status, review.Status));
	}

	private async Task NotifyPeopleAsync(IReadOnlyCollection<Guid> personIds, NotificationMessage message, CancellationToken cancellationToken)
	{
		if (personIds.Count == 0)
			return;
		var users = await db.Set<User>().AsNoTracking()
			.Where(u => u.IsActive && u.PersonId != null && personIds.Contains(u.PersonId.Value) && u.Id != currentUser.UserId)
			.Select(u => u.Id).ToListAsync(cancellationToken);
		await notifier.NotifyAsync(users, message, cancellationToken);
	}

	private static string Link(Guid reviewId) => $"/feedback/reviews/{reviewId}";

	private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

	private static string Excerpt(string body) => body.Length <= 140 ? body : body[..140] + "...";
}
