using FluentValidation;
using Quorum.Contracts.Comun;
using Quorum.Contracts.Errores;
using Quorum.Contracts.Incidencias;
using Quorum.Contracts.Seguridad;
using Quorum.Model.Incidencias;
using Quorum.Model.Personas;
using Quorum.Model.Seguridad;
using Quorum.Services.Notificaciones;
using Quorum.Services.Seguridad;

namespace Quorum.Services.Incidencias;

/// <summary>Incidents reported to HR about a person: report, follow-up notes, states and confidentiality.</summary>
public interface IIncidentService
{
	Task<PagedResult<IncidentListItemDto>> ListAsync(IncidentQuery query, CancellationToken cancellationToken = default);
	Task<IncidentDto> GetAsync(Guid id, CancellationToken cancellationToken = default);
	Task<IncidentDto> CreateAsync(SaveIncidentRequest request, CancellationToken cancellationToken = default);
	Task<IncidentDto> UpdateAsync(Guid id, SaveIncidentRequest request, CancellationToken cancellationToken = default);
	Task<IncidentDto> ChangeStateAsync(Guid id, ChangeIncidentStateRequest request, CancellationToken cancellationToken = default);
	Task<IncidentNoteDto> AddNoteAsync(Guid id, AddIncidentNoteRequest request, CancellationToken cancellationToken = default);
	Task<IncidentSummaryDto> SummaryAsync(CancellationToken cancellationToken = default);
	Task<IReadOnlyList<string>> CategoriesAsync(CancellationToken cancellationToken = default);
	Task<IReadOnlyList<LookupItem>> PeopleAsync(string? search, CancellationToken cancellationToken = default);
}

public sealed class SaveIncidentRequestValidator : AbstractValidator<SaveIncidentRequest>
{
	public SaveIncidentRequestValidator()
	{
		RuleFor(x => x.SubjectPersonId).NotEmpty();
		RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
		RuleFor(x => x.Description).NotEmpty().MaximumLength(8000);
		RuleFor(x => x.Category).NotEmpty().MaximumLength(100);
		RuleFor(x => x.Severity).IsInEnum();
		RuleFor(x => x.OccurredOn).NotEmpty();
	}
}

public sealed class ChangeIncidentStateRequestValidator : AbstractValidator<ChangeIncidentStateRequest>
{
	public ChangeIncidentStateRequestValidator()
	{
		RuleFor(x => x.State).IsInEnum();
		RuleFor(x => x.Note).MaximumLength(8000);
	}
}

public sealed class AddIncidentNoteRequestValidator : AbstractValidator<AddIncidentNoteRequest>
{
	public AddIncidentNoteRequestValidator() => RuleFor(x => x.Body).NotEmpty().MaximumLength(8000);
}

public sealed class IncidentService(
	QuorumDbContext db,
	ICurrentUser currentUser,
	IVisibilityService visibility,
	INotifier notifier,
	IAuditLogger audit,
	TimeProvider clock) : IIncidentService
{
	private bool CanManage => currentUser.IsAdministrator || currentUser.HasPermission(QuorumPermissions.Incidencias.Gestionar);

	public async Task<PagedResult<IncidentListItemDto>> ListAsync(IncidentQuery query, CancellationToken cancellationToken = default)
	{
		var incidents = await VisibleAsync(cancellationToken);
		if (query.State is { } state)
		{
			var status = state.ToModel();
			incidents = incidents.Where(i => i.Status == status);
		}
		if (query.Severity is { } severity)
		{
			var level = severity.ToModel();
			incidents = incidents.Where(i => i.Severity == level);
		}
		if (!string.IsNullOrWhiteSpace(query.Category))
		{
			var category = query.Category.Trim();
			incidents = incidents.Where(i => i.Category == category);
		}
		if (query.SubjectPersonId is { } subject)
			incidents = incidents.Where(i => i.SubjectPersonId == subject);
		if (query.ReportedByMe == true)
			incidents = incidents.Where(i => i.ReporterUserId == currentUser.UserId);
		if (PagingExtensions.LikePattern(query.Search) is { } like)
			incidents = incidents.Where(i => EF.Functions.ILike(i.Title, like) || EF.Functions.ILike(i.SubjectPerson.FirstName + " " + i.SubjectPerson.LastName, like)
				|| EF.Functions.ILike(i.Category, like));
		incidents = (query.Sort ?? string.Empty).ToLowerInvariant() switch
		{
			"title" => query.Desc ? incidents.OrderByDescending(i => i.Title) : incidents.OrderBy(i => i.Title),
			"subject" or "subjectname" => query.Desc ? incidents.OrderByDescending(i => i.SubjectPerson.LastName) : incidents.OrderBy(i => i.SubjectPerson.LastName),
			"severity" => query.Desc ? incidents.OrderByDescending(i => i.Severity == IncidentSeverity.High ? 3 : i.Severity == IncidentSeverity.Medium ? 2 : 1)
				: incidents.OrderBy(i => i.Severity == IncidentSeverity.High ? 3 : i.Severity == IncidentSeverity.Medium ? 2 : 1),
			"occurredon" => query.Desc ? incidents.OrderByDescending(i => i.OccurredOn) : incidents.OrderBy(i => i.OccurredOn),
			_ => incidents.OrderByDescending(i => i.CreatedAt),
		};
		var page = await incidents.Select(i => new
			{
				i.Id, i.Title, i.Category, i.Severity, i.Status, i.SubjectPersonId, Subject = i.SubjectPerson.FirstName + " " + i.SubjectPerson.LastName,
				Reporter = i.ReporterUser.DisplayName, i.OccurredOn, i.CreatedAt, i.ResolvedAt, i.IsConfidential, Notes = i.Notes.Count,
			})
			.ToPagedResultAsync(query, cancellationToken);
		var items = page.Items.Select(i => new IncidentListItemDto(i.Id, i.Title, i.Category, i.Severity.ToLevel(), i.Status.ToState(), i.SubjectPersonId, i.Subject,
			i.Reporter, i.OccurredOn, i.CreatedAt, i.ResolvedAt, i.IsConfidential, i.Notes)).ToList();
		return new PagedResult<IncidentListItemDto>(items, page.Total, page.Page, page.PageSize);
	}

	public async Task<IncidentDto> GetAsync(Guid id, CancellationToken cancellationToken = default)
	{
		var incident = await LoadAsync(id, false, cancellationToken);
		var access = await EnsureVisibleAsync(incident, cancellationToken);
		return ToDto(incident, access);
	}

	public async Task<IncidentDto> CreateAsync(SaveIncidentRequest request, CancellationToken cancellationToken = default)
	{
		if (currentUser.UserId is not { } userId)
			throw new ForbiddenException();
		var subject = await db.Set<Person>().AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.SubjectPersonId && p.IsActive, cancellationToken)
			?? throw new ValidationRuleException("La persona no existe o está inactiva.", ErrorCodes.Incidents.PersonNotFound);
		if (subject.Id == currentUser.PersonId)
			throw new ValidationRuleException("No podés reportar una incidencia sobre vos mismo.", ErrorCodes.Incidents.SelfReport);

		var incident = new HrIncident
		{
			SubjectPersonId = subject.Id,
			ReporterUserId = userId,
			Status = IncidentStatus.Open,
		};
		Apply(incident, request);
		db.Add(incident);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(IncidentAuditActions.Created, nameof(HrIncident), incident.Id.ToString(), new { incident.SubjectPersonId, incident.Severity, incident.IsConfidential }, cancellationToken);

		// HR is told without the details of a confidential case (the notification can end up in an email).
		var hr = await ManagersAsync(cancellationToken);
		var body = incident.IsConfidential
			? "Incidencia confidencial. Ingresá a Quorum para verla."
			: $"{subject.FullName} · {incident.Category} · severidad {SeverityText(incident.Severity)}";
		await notifier.NotifyAsync(hr.Where(u => u != userId), new NotificationMessage(IncidentNotificationKinds.Created,
			incident.IsConfidential ? "Nueva incidencia confidencial" : $"Nueva incidencia: {incident.Title}", body, Link(incident.Id)), cancellationToken);
		return await GetAsync(incident.Id, cancellationToken);
	}

	public async Task<IncidentDto> UpdateAsync(Guid id, SaveIncidentRequest request, CancellationToken cancellationToken = default)
	{
		EnsureManager();
		var incident = await LoadAsync(id, true, cancellationToken);
		if (request.SubjectPersonId != incident.SubjectPersonId)
		{
			if (!await db.Set<Person>().AnyAsync(p => p.Id == request.SubjectPersonId && p.IsActive, cancellationToken))
				throw new ValidationRuleException("La persona no existe o está inactiva.", ErrorCodes.Incidents.PersonNotFound);
			incident.SubjectPersonId = request.SubjectPersonId;
		}
		Apply(incident, request);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(IncidentAuditActions.Updated, nameof(HrIncident), id.ToString(), new { incident.Severity, incident.IsConfidential, incident.Category }, cancellationToken);
		return await GetAsync(id, cancellationToken);
	}

	public async Task<IncidentDto> ChangeStateAsync(Guid id, ChangeIncidentStateRequest request, CancellationToken cancellationToken = default)
	{
		EnsureManager();
		var incident = await LoadAsync(id, true, cancellationToken);
		var target = request.State.ToModel();
		var note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
		if (IncidentRules.RequiresNote(target) && note is null)
			throw new ValidationRuleException("Para resolver la incidencia escribí una nota de cierre.", ErrorCodes.Incidents.ResolutionNoteRequired);
		var previous = incident.Status;
		incident.ResolvedAt = IncidentRules.ResolvedAt(previous, target, incident.ResolvedAt, clock.GetUtcNow());
		incident.Status = target;
		if (note is not null)
			db.Add(new HrIncidentNote { IncidentId = id, AuthorUserId = currentUser.UserId!.Value, Body = note });
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(IncidentAuditActions.StateChanged, nameof(HrIncident), id.ToString(), new { from = previous, to = target }, cancellationToken);
		if (previous != target && incident.ReporterUserId != currentUser.UserId)
			await notifier.NotifyAsync(incident.ReporterUserId, new NotificationMessage(IncidentNotificationKinds.StateChanged,
				$"La incidencia \"{incident.Title}\" está {StateText(target)}", note is null ? null : Excerpt(note), Link(id)), cancellationToken);
		return await GetAsync(id, cancellationToken);
	}

	public async Task<IncidentNoteDto> AddNoteAsync(Guid id, AddIncidentNoteRequest request, CancellationToken cancellationToken = default)
	{
		var incident = await LoadAsync(id, true, cancellationToken);
		var access = await EnsureVisibleAsync(incident, cancellationToken);
		if (!IncidentRules.Permissions(access).AddNote || currentUser.UserId is not { } userId)
			throw new ForbiddenException("Solo RRHH y quien reportó pueden agregar notas.");
		var note = new HrIncidentNote { IncidentId = id, AuthorUserId = userId, Body = request.Body.Trim() };
		db.Add(note);
		await db.SaveChangesAsync(cancellationToken);

		var author = await db.Set<User>().AsNoTracking().Where(u => u.Id == userId).Select(u => u.DisplayName).FirstAsync(cancellationToken);
		var recipients = access.CanManage ? [incident.ReporterUserId] : await ManagersAsync(cancellationToken);
		await notifier.NotifyAsync(recipients.Where(u => u != userId), new NotificationMessage(IncidentNotificationKinds.Note,
			$"{author} agregó una nota a una incidencia", incident.IsConfidential ? null : incident.Title, Link(id)), cancellationToken);
		return new IncidentNoteDto(note.Id, author, note.Body, note.CreatedAt);
	}

	public async Task<IncidentSummaryDto> SummaryAsync(CancellationToken cancellationToken = default)
	{
		var incidents = await VisibleAsync(cancellationToken);
		var since = clock.GetUtcNow().AddDays(-30);
		var counts = await incidents.GroupBy(_ => 1).Select(g => new
		{
			Open = g.Count(i => i.Status == IncidentStatus.Open),
			InReview = g.Count(i => i.Status == IncidentStatus.InReview),
			High = g.Count(i => i.Status != IncidentStatus.Resolved && i.Severity == IncidentSeverity.High),
			Resolved = g.Count(i => i.Status == IncidentStatus.Resolved && i.ResolvedAt >= since),
		}).FirstOrDefaultAsync(cancellationToken);
		return counts is null ? new IncidentSummaryDto(0, 0, 0, 0) : new IncidentSummaryDto(counts.Open, counts.InReview, counts.High, counts.Resolved);
	}

	public async Task<IReadOnlyList<string>> CategoriesAsync(CancellationToken cancellationToken = default)
	{
		var used = await (await VisibleAsync(cancellationToken)).Select(i => i.Category).Distinct().ToListAsync(cancellationToken);
		return IncidentCategories.Defaults.Concat(used.Where(c => !IncidentCategories.Defaults.Contains(c, StringComparer.OrdinalIgnoreCase)).Order(StringComparer.CurrentCulture)).ToList();
	}

	public async Task<IReadOnlyList<LookupItem>> PeopleAsync(string? search, CancellationToken cancellationToken = default)
	{
		var people = db.Set<Person>().AsNoTracking().Where(p => p.IsActive);
		if (currentUser.PersonId is { } me)
			people = people.Where(p => p.Id != me);
		if (PagingExtensions.LikePattern(search) is { } like)
			people = people.Where(p => EF.Functions.ILike(p.FirstName + " " + p.LastName, like) || EF.Functions.ILike(p.Email, like));
		return await people.OrderBy(p => p.LastName).ThenBy(p => p.FirstName).Take(20)
			.Select(p => new LookupItem(p.Id, p.FirstName + " " + p.LastName, p.JobRole.Name)).ToListAsync(cancellationToken);
	}

	// ---- helpers ----

	private async Task<IQueryable<HrIncident>> VisibleAsync(CancellationToken cancellationToken)
	{
		var incidents = db.Set<HrIncident>().AsNoTracking();
		if (CanManage)
			return incidents;
		var userId = currentUser.UserId;
		var team = (await visibility.GetScopeAsync(cancellationToken)).Team.ToList();
		return incidents.Where(i => i.ReporterUserId == userId || (!i.IsConfidential && team.Contains(i.SubjectPersonId)));
	}

	private async Task<IncidentAccess> EnsureVisibleAsync(HrIncident incident, CancellationToken cancellationToken)
	{
		var isManager = !CanManage && (await visibility.GetScopeAsync(cancellationToken)).IncludesInTeam(incident.SubjectPersonId);
		var access = new IncidentAccess(CanManage, incident.ReporterUserId == currentUser.UserId, isManager);
		if (!IncidentRules.CanSee(access, incident.IsConfidential))
			throw new NotFoundException("No se encontró la incidencia.");
		return access;
	}

	private void EnsureManager()
	{
		if (!CanManage)
			throw new ForbiddenException("Solo RRHH puede gestionar incidencias.");
	}

	private async Task<HrIncident> LoadAsync(Guid id, bool tracking, CancellationToken cancellationToken)
	{
		var query = db.Set<HrIncident>().Include(i => i.SubjectPerson).Include(i => i.ReporterUser).Include(i => i.Notes).ThenInclude(n => n.AuthorUser).AsSplitQuery();
		if (!tracking)
			query = query.AsNoTracking();
		return await query.FirstOrDefaultAsync(i => i.Id == id, cancellationToken) ?? throw new NotFoundException("No se encontró la incidencia.");
	}

	/// <summary>Active users with Incidencias.Gestionar (HR and administrators).</summary>
	private Task<List<Guid>> ManagersAsync(CancellationToken cancellationToken) =>
		db.Set<User>().AsNoTracking()
			.Where(u => u.IsActive && u.UserRoles.Any(ur => ur.Role.Permissions.Any(p => p.Permission == QuorumPermissions.Incidencias.Gestionar)))
			.Select(u => u.Id).ToListAsync(cancellationToken);

	private static void Apply(HrIncident incident, SaveIncidentRequest request)
	{
		incident.Title = request.Title.Trim();
		incident.Description = request.Description.Trim();
		incident.Category = request.Category.Trim();
		incident.Severity = request.Severity.ToModel();
		incident.OccurredOn = request.OccurredOn;
		incident.IsConfidential = request.IsConfidential;
	}

	private static IncidentDto ToDto(HrIncident i, IncidentAccess access) => new(
		i.Id, i.Title, i.Description, i.Category, i.Severity.ToLevel(), i.Status.ToState(), i.SubjectPersonId, i.SubjectPerson.FullName,
		i.ReporterUserId, i.ReporterUser.DisplayName, i.OccurredOn, i.CreatedAt, i.ResolvedAt, i.IsConfidential,
		i.Notes.OrderBy(n => n.CreatedAt).Select(n => new IncidentNoteDto(n.Id, n.AuthorUser.DisplayName, n.Body, n.CreatedAt)).ToList(),
		IncidentRules.Permissions(access));

	private static string Link(Guid id) => $"/incidencias?id={id}";

	private static string SeverityText(IncidentSeverity severity) => severity switch
	{
		IncidentSeverity.High => "alta",
		IncidentSeverity.Medium => "media",
		_ => "baja",
	};

	private static string StateText(IncidentStatus status) => status switch
	{
		IncidentStatus.InReview => "en revisión",
		IncidentStatus.Resolved => "resuelta",
		_ => "abierta",
	};

	private static string Excerpt(string body) => body.Length <= 140 ? body : body[..140] + "...";
}
