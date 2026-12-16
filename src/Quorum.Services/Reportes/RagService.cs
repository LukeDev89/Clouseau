using System.Globalization;
using System.Text;
using FluentValidation;
using Quorum.Contracts.Errores;
using Quorum.Contracts.Reportes;
using Quorum.Contracts.Seguridad;
using Quorum.Model.Clientes;
using Quorum.Model.Horas;
using Quorum.Model.Proyectos;
using Quorum.Model.Reportes;
using Quorum.Model.Seguridad;
using Quorum.Model.Tableros;
using Quorum.Services.Notificaciones;
using Quorum.Services.Reportes.Calculation;
using Quorum.Services.Seguridad;

namespace Quorum.Services.Reportes;

/// <summary>Weekly RAG per project: factors, automatic metrics, override, publication and portfolio.</summary>
public interface IRagService
{
	Task<IReadOnlyList<RagFactorDto>> FactorsAsync(CancellationToken cancellationToken = default);
	Task<RagFactorDto> CreateFactorAsync(SaveRagFactorRequest request, CancellationToken cancellationToken = default);
	Task<RagFactorDto> UpdateFactorAsync(Guid id, SaveRagFactorRequest request, CancellationToken cancellationToken = default);
	Task DeleteFactorAsync(Guid id, CancellationToken cancellationToken = default);
	Task<RagReportDto> GetAsync(Guid projectId, DateOnly week, CancellationToken cancellationToken = default);
	Task<RagReportDto> SaveAsync(Guid projectId, DateOnly week, SaveRagReportRequest request, CancellationToken cancellationToken = default);
	Task<RagPublishResultDto> PublishAsync(Guid projectId, DateOnly week, CancellationToken cancellationToken = default);
	Task<IReadOnlyList<RagHistoryPointDto>> HistoryAsync(Guid projectId, int weeks, CancellationToken cancellationToken = default);
	Task<RagPortfolioDto> PortfolioAsync(RagPortfolioQuery query, CancellationToken cancellationToken = default);
}

public sealed class SaveRagFactorRequestValidator : AbstractValidator<SaveRagFactorRequest>
{
	public SaveRagFactorRequestValidator()
	{
		RuleFor(x => x.Name).NotEmpty().WithMessage("Indicá el nombre.").MaximumLength(150).WithMessage("El nombre admite hasta 150 caracteres.");
		RuleFor(x => x.Description).MaximumLength(1000).WithMessage("La descripción admite hasta 1000 caracteres.");
		RuleFor(x => x.Kind).Must(k => Enum.TryParse<RagFactorKind>(k, out _)).WithMessage("El tipo tiene que ser automático o manual.");
		RuleFor(x => x.MetricCode).Must(m => m is null || Enum.TryParse<RagMetric>(m, out _)).WithMessage("La métrica no existe.");
		RuleFor(x => x.Weight).InclusiveBetween(0, 100).WithMessage("El peso va de 0 a 100.");
	}
}

public sealed class RagService(
	QuorumDbContext db,
	ICurrentUser currentUser,
	IReportAccessService accessService,
	IReportDataLoader loader,
	IEnumerable<IPublicadorEnMuro> wallPublishers,
	INotifier notifier,
	IAuditLogger audit,
	TimeProvider clock) : IRagService
{
	private DateOnly Today => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

	/// <summary>Monday of the week of the date.</summary>
	public static DateOnly WeekStartOf(DateOnly date) => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));

	// ------------------------------------------------------------ factors

	public async Task<IReadOnlyList<RagFactorDto>> FactorsAsync(CancellationToken cancellationToken = default) =>
		(await db.Set<RagFactor>().AsNoTracking().OrderBy(f => f.Order).ThenBy(f => f.Name).ToListAsync(cancellationToken)).Select(ToDto).ToList();

	public async Task<RagFactorDto> CreateFactorAsync(SaveRagFactorRequest request, CancellationToken cancellationToken = default)
	{
		var factor = new RagFactor();
		await ApplyAsync(factor, request, cancellationToken);
		db.Set<RagFactor>().Add(factor);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync("rag.factor.create", nameof(RagFactor), factor.Id.ToString(), request, cancellationToken);
		return ToDto(factor);
	}

	public async Task<RagFactorDto> UpdateFactorAsync(Guid id, SaveRagFactorRequest request, CancellationToken cancellationToken = default)
	{
		var factor = await db.Set<RagFactor>().FirstOrDefaultAsync(f => f.Id == id, cancellationToken) ?? throw new NotFoundException();
		await ApplyAsync(factor, request, cancellationToken);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync("rag.factor.update", nameof(RagFactor), factor.Id.ToString(), request, cancellationToken);
		return ToDto(factor);
	}

	public async Task DeleteFactorAsync(Guid id, CancellationToken cancellationToken = default)
	{
		var factor = await db.Set<RagFactor>().FirstOrDefaultAsync(f => f.Id == id, cancellationToken) ?? throw new NotFoundException();
		if (await db.Set<RagReportItem>().AnyAsync(i => i.RagFactorId == id, cancellationToken))
			throw new QuorumException(ErrorCodes.Reports.RagFactorInUse, "The factor is used by saved RAG reports: deactivate it instead.");
		db.Remove(factor);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync("rag.factor.delete", nameof(RagFactor), id.ToString(), new { factor.Name }, cancellationToken);
	}

	private async Task ApplyAsync(RagFactor factor, SaveRagFactorRequest request, CancellationToken cancellationToken)
	{
		var name = request.Name.Trim();
		if (await db.Set<RagFactor>().AnyAsync(f => f.Id != factor.Id && f.Name == name, cancellationToken))
			throw new QuorumException(ErrorCodes.Reports.RagFactorDuplicateName, "Another factor already has that name.");
		var kind = Enum.Parse<RagFactorKind>(request.Kind);
		RagMetric? metric = request.MetricCode is null ? null : Enum.Parse<RagMetric>(request.MetricCode);
		if (kind == RagFactorKind.Automatic && metric is null)
			throw new ValidationRuleException("An automatic factor needs a metric.", ErrorCodes.Reports.RagFactorMetricRequired);
		factor.Name = name;
		factor.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
		factor.Kind = kind;
		factor.MetricCode = kind == RagFactorKind.Automatic ? metric : null;
		var defaults = metric is { } m && kind == RagFactorKind.Automatic ? RagCalculator.DefaultThresholds(m) : default((decimal, decimal)?);
		factor.AmberThreshold = kind == RagFactorKind.Automatic ? request.AmberThreshold ?? defaults?.Item1 : null;
		factor.RedThreshold = kind == RagFactorKind.Automatic ? request.RedThreshold ?? defaults?.Item2 : null;
		factor.Weight = request.Weight;
		factor.IsActive = request.IsActive;
		factor.Order = request.Order;
	}

	private static RagFactorDto ToDto(RagFactor f) => new()
	{
		Id = f.Id,
		Name = f.Name,
		Description = f.Description,
		Kind = f.Kind.ToString(),
		MetricCode = f.MetricCode?.ToString(),
		AmberThreshold = f.AmberThreshold,
		RedThreshold = f.RedThreshold,
		Weight = f.Weight,
		IsActive = f.IsActive,
		Order = f.Order,
	};

	// ------------------------------------------------------------ weekly report

	public async Task<RagReportDto> GetAsync(Guid projectId, DateOnly week, CancellationToken cancellationToken = default)
	{
		var project = await VisibleProjectAsync(projectId, cancellationToken);
		var weekStart = WeekStartOf(week);
		var report = await db.Set<RagReport>().AsNoTracking()
			.Include(r => r.Items)
			.Include(r => r.AuthorUser)
			.FirstOrDefaultAsync(r => r.ProjectId == projectId && r.WeekStart == weekStart, cancellationToken);
		var factors = await ActiveFactorsAsync(cancellationToken);
		var reference = ReferenceDate(weekStart);

		// Published reports are frozen; drafts always show fresh automatic values.
		List<ItemState> items;
		if (report?.PublishedAt is not null)
		{
			var allFactors = await db.Set<RagFactor>().AsNoTracking().ToDictionaryAsync(f => f.Id, cancellationToken);
			items = report.Items
				.Where(i => allFactors.ContainsKey(i.RagFactorId))
				.Select(i => new ItemState(allFactors[i.RagFactorId], i.Status, i.Value, allFactors[i.RagFactorId].Kind == RagFactorKind.Manual || i.Value is not null, i.Comment))
				.OrderBy(i => i.Factor.Order).ToList();
		}
		else
		{
			var metrics = await ComputeMetricsAsync(project, reference, factors, cancellationToken);
			items = BuildItems(factors, metrics, report?.Items, null);
		}
		return ToDto(project, weekStart, reference, report, items);
	}

	public async Task<RagReportDto> SaveAsync(Guid projectId, DateOnly week, SaveRagReportRequest request, CancellationToken cancellationToken = default)
	{
		var project = await VisibleProjectAsync(projectId, cancellationToken);
		EnsureCanEdit(project);
		var weekStart = WeekStartOf(week);
		var report = await UpsertAsync(project, weekStart, request, cancellationToken);
		return await GetAsync(project.Id, report.WeekStart, cancellationToken);
	}

	public async Task<RagPublishResultDto> PublishAsync(Guid projectId, DateOnly week, CancellationToken cancellationToken = default)
	{
		var project = await VisibleProjectAsync(projectId, cancellationToken);
		EnsureCanEdit(project);
		var weekStart = WeekStartOf(week);
		var existing = await db.Set<RagReport>().AsNoTracking().Include(r => r.Items)
			.FirstOrDefaultAsync(r => r.ProjectId == projectId && r.WeekStart == weekStart, cancellationToken);

		// Publishing recomputes the automatic factors one last time with what is saved (or the computed draft).
		var request = new SaveRagReportRequest
		{
			OverrideStatus = existing?.OverrideReason is not null ? existing.OverallStatus.ToString() : null,
			OverrideReason = existing?.OverrideReason,
			Summary = existing?.Summary,
			Achievements = existing?.Achievements,
			Risks = existing?.Risks,
			NextSteps = existing?.NextSteps,
			Items = existing?.Items.Select(i => new SaveRagItemRequest { FactorId = i.RagFactorId, Status = i.Status.ToString(), Comment = i.Comment }).ToList() ?? [],
		};
		var report = await UpsertAsync(project, weekStart, request, cancellationToken);

		var now = clock.GetUtcNow();
		var dto = await GetAsync(project.Id, weekStart, cancellationToken);
		Guid? postId = null;
		if (wallPublishers.FirstOrDefault() is { } publisher)
			postId = await publisher.PublicarAsync(new PublicacionDeSistema("Project", null, project.Id, currentUser.UserId!.Value, PostBody(dto), nameof(RagReport), report.Id), cancellationToken);

		var tracked = await db.Set<RagReport>().FirstAsync(r => r.Id == report.Id, cancellationToken);
		tracked.PublishedAt = now;
		tracked.PostId = postId ?? tracked.PostId;
		await db.SaveChangesAsync(cancellationToken);

		var people = await db.Set<ProjectAssignment>().AsNoTracking()
			.Where(a => a.ProjectId == project.Id && a.From <= Today && (a.To == null || a.To >= Today))
			.Select(a => a.PersonId)
			.ToListAsync(cancellationToken);
		if (project.ManagerPersonId is { } managerId)
			people.Add(managerId);
		var users = await db.Set<User>().AsNoTracking()
			.Where(u => u.IsActive && u.PersonId != null && people.Contains(u.PersonId.Value) && u.Id != currentUser.UserId)
			.Select(u => u.Id)
			.ToListAsync(cancellationToken);
		if (users.Count > 0)
		{
			await notifier.NotifyAsync(users, new NotificationMessage(
				"rag.published",
				$"RAG publicado: {project.Code} · {project.Name}",
				$"Semana del {weekStart.ToString("d/M/yyyy", CultureInfo.InvariantCulture)}: {StatusText(dto.OverallStatus)}.",
				$"/reportes/rag/{project.Id}?semana={weekStart:yyyy-MM-dd}"), cancellationToken);
		}
		await audit.LogAsync("rag.publish", nameof(RagReport), report.Id.ToString(), new { project.Code, weekStart, dto.OverallStatus, postId }, cancellationToken);
		return new RagPublishResultDto(now, tracked.PostId, users.Count);
	}

	public async Task<IReadOnlyList<RagHistoryPointDto>> HistoryAsync(Guid projectId, int weeks, CancellationToken cancellationToken = default)
	{
		await VisibleProjectAsync(projectId, cancellationToken);
		var since = WeekStartOf(Today).AddDays(-7 * (Math.Clamp(weeks, 1, 260) - 1));
		return await db.Set<RagReport>().AsNoTracking()
			.Where(r => r.ProjectId == projectId && r.WeekStart >= since)
			.OrderBy(r => r.WeekStart)
			.Select(r => new RagHistoryPointDto(r.WeekStart, r.OverallStatus.ToString(), r.ComputedStatus.ToString(), r.OverrideReason != null, r.PublishedAt != null))
			.ToListAsync(cancellationToken);
	}

	public async Task<RagPortfolioDto> PortfolioAsync(RagPortfolioQuery query, CancellationToken cancellationToken = default)
	{
		var access = await accessService.GetForRagAsync(cancellationToken);
		var projects = access.Projects(db.Set<Project>().AsNoTracking());
		if (query.ProjectStatus is { } ps && Enum.TryParse<ProjectStatus>(ps, out var projectStatus))
			projects = projects.Where(p => p.Status == projectStatus);
		else
			projects = projects.Where(p => p.Status != ProjectStatus.Closed);
		if (query.ClientId is { } clientId)
			projects = projects.Where(p => p.ClientId == clientId);
		if (query.ManagerPersonId is { } managerId)
			projects = projects.Where(p => p.ManagerPersonId == managerId);
		if (PagingExtensions.LikePattern(query.Search) is { } like)
			projects = projects.Where(p => EF.Functions.ILike(p.Code, like) || EF.Functions.ILike(p.Name, like));

		var list = await projects.OrderBy(p => p.Code)
			.Select(p => new
			{
				p.Id, p.Code, p.Name, p.Status,
				ClientName = p.Client != null ? p.Client.Name : null,
				ManagerName = p.ManagerPerson != null ? p.ManagerPerson.FirstName + " " + p.ManagerPerson.LastName : null,
			})
			.ToListAsync(cancellationToken);
		var ids = list.Select(p => p.Id).ToList();
		var since = WeekStartOf(Today).AddDays(-7 * 11);
		var history = await db.Set<RagReport>().AsNoTracking()
			.Where(r => ids.Contains(r.ProjectId))
			.OrderByDescending(r => r.WeekStart)
			.Select(r => new { r.ProjectId, r.WeekStart, r.OverallStatus, r.ComputedStatus, Overridden = r.OverrideReason != null, Published = r.PublishedAt != null })
			.ToListAsync(cancellationToken);
		var byProject = history.ToLookup(h => h.ProjectId);

		var items = new List<RagPortfolioItemDto>();
		foreach (var p in list)
		{
			var reports = byProject[p.Id].ToList();
			var current = reports.FirstOrDefault();
			var previous = reports.Skip(1).FirstOrDefault();
			var trend = Trend(current?.OverallStatus, previous?.OverallStatus);
			var recent = reports.Where(r => r.WeekStart >= since).OrderBy(r => r.WeekStart)
				.Select(r => new RagHistoryPointDto(r.WeekStart, r.OverallStatus.ToString(), r.ComputedStatus.ToString(), r.Overridden, r.Published))
				.ToList();
			items.Add(new RagPortfolioItemDto(p.Id, p.Code, p.Name, p.ClientName, p.ManagerName, p.Status.ToString(), current?.WeekStart,
				current?.OverallStatus.ToString(), previous?.OverallStatus.ToString(), trend, current?.Published ?? false, recent));
		}
		var summary = items;
		if (query.RagStatus is { } rs)
			items = rs == "None" ? items.Where(i => i.CurrentStatus is null).ToList() : items.Where(i => i.CurrentStatus == rs).ToList();
		return new RagPortfolioDto(items,
			summary.Count(i => i.CurrentStatus == RagStatusCodes.Green),
			summary.Count(i => i.CurrentStatus == RagStatusCodes.Amber),
			summary.Count(i => i.CurrentStatus == RagStatusCodes.Red),
			summary.Count(i => i.CurrentStatus is null));
	}

	// ------------------------------------------------------------ internals

	/// <summary>Trend of the last report against the previous one (Green &lt; Amber &lt; Red).</summary>
	internal static string Trend(RagStatus? current, RagStatus? previous)
	{
		if (current is null)
			return "None";
		if (previous is null)
			return "New";
		if (current < previous)
			return "Improving";
		return current > previous ? "Worsening" : "Stable";
	}


	private sealed record ItemState(RagFactor Factor, RagStatus Status, decimal? Value, bool HasData, string? Comment);

	private DateOnly ReferenceDate(DateOnly weekStart)
	{
		var end = weekStart.AddDays(6);
		if (end < Today)
			return end;
		return Today < weekStart ? weekStart : Today;
	}

	private async Task<List<RagFactor>> ActiveFactorsAsync(CancellationToken cancellationToken) =>
		await db.Set<RagFactor>().AsNoTracking().Where(f => f.IsActive).OrderBy(f => f.Order).ThenBy(f => f.Name).ToListAsync(cancellationToken);

	private async Task<Project> VisibleProjectAsync(Guid projectId, CancellationToken cancellationToken)
	{
		var project = await db.Set<Project>().AsNoTracking()
			.Include(p => p.Client)
			.Include(p => p.ManagerPerson)
			.FirstOrDefaultAsync(p => p.Id == projectId, cancellationToken) ?? throw new NotFoundException();
		var access = await accessService.GetForRagAsync(cancellationToken);
		if (!access.CanSeeProject(projectId))
			throw new ForbiddenException("The project is not visible for the user.", ErrorCodes.Reports.ProjectNotVisible);
		return project;
	}

	private bool CanEdit(Project project) =>
		currentUser.HasPermission(QuorumPermissions.Rag.Editar)
		&& (currentUser.IsAdministrator || currentUser.HasPermission(QuorumPermissions.Rag.Configurar)
			|| (project.ManagerPersonId is not null && project.ManagerPersonId == currentUser.PersonId));

	private void EnsureCanEdit(Project project)
	{
		if (!CanEdit(project))
			throw new ForbiddenException("Only the project manager can edit its RAG.", ErrorCodes.Reports.ProjectNotVisible);
	}

	private static List<ItemState> BuildItems(IEnumerable<RagFactor> factors, IReadOnlyDictionary<RagMetric, decimal?> metrics, IEnumerable<RagReportItem>? saved, SaveRagReportRequest? request)
	{
		var savedItems = saved?.ToDictionary(i => i.RagFactorId) ?? [];
		var requested = request?.Items.GroupBy(i => i.FactorId).ToDictionary(g => g.Key, g => g.Last()) ?? [];
		var items = new List<ItemState>();
		foreach (var factor in factors)
		{
			var comment = requested.TryGetValue(factor.Id, out var req) ? Clean(req.Comment) : savedItems.GetValueOrDefault(factor.Id)?.Comment;
			if (factor.Kind == RagFactorKind.Automatic && factor.MetricCode is { } metric)
			{
				var value = metrics.GetValueOrDefault(metric);
				var status = value is { } v ? RagCalculator.Evaluate(metric, v, factor.AmberThreshold, factor.RedThreshold) : RagStatus.Green;
				items.Add(new ItemState(factor, status, value, value is not null, comment));
			}
			else
			{
				RagStatus status;
				if (req?.Status is { } s)
					status = Enum.TryParse<RagStatus>(s, out var parsed) && RagStatusCodes.IsValid(s)
						? parsed
						: throw new ValidationRuleException("Invalid RAG status.", ErrorCodes.Reports.InvalidRagStatus);
				else
					status = savedItems.GetValueOrDefault(factor.Id)?.Status ?? RagStatus.Green;
				items.Add(new ItemState(factor, status, null, true, comment));
			}
		}
		return items;
	}

	private async Task<RagReport> UpsertAsync(Project project, DateOnly weekStart, SaveRagReportRequest request, CancellationToken cancellationToken)
	{
		var factors = await ActiveFactorsAsync(cancellationToken);
		var reference = ReferenceDate(weekStart);
		var metrics = await ComputeMetricsAsync(project, reference, factors, cancellationToken);
		var report = await db.Set<RagReport>().Include(r => r.Items)
			.FirstOrDefaultAsync(r => r.ProjectId == project.Id && r.WeekStart == weekStart, cancellationToken);
		var items = BuildItems(factors, metrics, report?.Items, request);
		var computed = RagCalculator.Overall(items.Select(i => new RagFactorResult(i.Status, i.Factor.Weight, i.HasData)));

		RagStatus overall = computed;
		string? reason = null;
		if (request.OverrideStatus is { } o)
		{
			if (!RagStatusCodes.IsValid(o))
				throw new ValidationRuleException("Invalid RAG status.", ErrorCodes.Reports.InvalidRagStatus);
			var overrideStatus = Enum.Parse<RagStatus>(o);
			if (overrideStatus != computed)
			{
				reason = Clean(request.OverrideReason)
					?? throw new ValidationRuleException("Overriding the computed status needs a reason.", ErrorCodes.Reports.OverrideReasonRequired);
				overall = overrideStatus;
			}
		}

		var isNew = report is null;
		report ??= new RagReport { ProjectId = project.Id, WeekStart = weekStart };
		var previousOverall = isNew ? (RagStatus?)null : report.OverallStatus;
		var previousReason = report.OverrideReason;
		report.ComputedStatus = computed;
		report.OverallStatus = overall;
		report.OverrideReason = reason;
		report.Summary = Clean(request.Summary);
		report.Achievements = Clean(request.Achievements);
		report.Risks = Clean(request.Risks);
		report.NextSteps = Clean(request.NextSteps);
		report.AuthorUserId = currentUser.UserId ?? throw new ForbiddenException();

		var byFactor = report.Items.ToDictionary(i => i.RagFactorId);
		foreach (var item in items)
		{
			if (!byFactor.TryGetValue(item.Factor.Id, out var entity))
			{
				entity = new RagReportItem { RagFactorId = item.Factor.Id };
				report.Items.Add(entity);
				if (!isNew)
					db.Add(entity);
			}
			entity.Status = item.Status;
			entity.Value = item.Value;
			entity.Comment = item.Comment;
		}
		var activeIds = items.Select(i => i.Factor.Id).ToHashSet();
		foreach (var stale in report.Items.Where(i => !activeIds.Contains(i.RagFactorId)).ToList())
		{
			report.Items.Remove(stale);
			db.Remove(stale);
		}
		if (isNew)
			db.Add(report);
		await db.SaveChangesAsync(cancellationToken);

		if (reason is not null && (reason != previousReason || previousOverall != overall))
			await audit.LogAsync("rag.override", nameof(RagReport), report.Id.ToString(), new { project.Code, weekStart, Computed = computed.ToString(), Overall = overall.ToString(), Reason = reason }, cancellationToken);
		return report;
	}

	/// <summary>Values of the automatic metrics of the project at the reference date (null = not enough data).</summary>
	private async Task<IReadOnlyDictionary<RagMetric, decimal?>> ComputeMetricsAsync(Project project, DateOnly reference, IReadOnlyCollection<RagFactor> factors, CancellationToken cancellationToken)
	{
		var needed = factors.Where(f => f.Kind == RagFactorKind.Automatic && f.MetricCode is not null).Select(f => f.MetricCode!.Value).ToHashSet();
		var values = new Dictionary<RagMetric, decimal?>();
		if (needed.Count == 0)
			return values;

		var items = await db.Set<WorkItem>().AsNoTracking()
			.Where(w => w.ProjectId == project.Id && w.IsActive)
			.Select(w => new { w.OriginalEstimateHours, w.StateCategory, w.SprintStart, w.SprintEnd })
			.ToListAsync(cancellationToken);

		if (needed.Contains(RagMetric.HoursDeviation))
		{
			var charged = await db.Set<TimeEntry>().AsNoTracking().Where(e => e.ProjectId == project.Id && e.Date <= reference).SumAsync(e => e.Hours, cancellationToken);
			var total = items.Sum(i => i.OriginalEstimateHours ?? 0m);
			var done = items.Where(i => i.StateCategory == StateCategory.Done).Sum(i => i.OriginalEstimateHours ?? 0m);
			values[RagMetric.HoursDeviation] = RagCalculator.HoursDeviation(charged, project.BudgetHours, done, total);
		}

		if (needed.Contains(RagMetric.ContractConsumption))
		{
			decimal? value = null;
			if (project.ContractId is { } contractId)
			{
				var contracted = await db.Set<Contract>().AsNoTracking().Where(c => c.Id == contractId).Select(c => c.MonthlyHours).FirstOrDefaultAsync(cancellationToken);
				var monthStart = ProfitabilityCalculator.MonthStart(reference);
				var monthHours = await db.Set<TimeEntry>().AsNoTracking()
					.Where(e => e.IsBillable && e.Project.ContractId == contractId && e.Date >= monthStart && e.Date <= reference)
					.SumAsync(e => e.Hours, cancellationToken);
				value = RagCalculator.ContractConsumption(monthHours, contracted, RagCalculator.MonthElapsedFraction(reference));
			}
			values[RagMetric.ContractConsumption] = value;
		}

		if (needed.Contains(RagMetric.SprintProgress))
		{
			var sprint = items.Where(i => i.SprintStart <= reference && i.SprintEnd >= reference)
				.OrderByDescending(i => i.SprintStart).Select(i => new { Start = i.SprintStart!.Value, End = i.SprintEnd!.Value }).FirstOrDefault();
			decimal? value = null;
			if (sprint is not null)
			{
				var inSprint = items.Where(i => i.SprintStart == sprint.Start && i.SprintEnd == sprint.End).ToList();
				value = RagCalculator.SprintProgress(
					inSprint.Where(i => i.StateCategory == StateCategory.Done).Sum(i => i.OriginalEstimateHours ?? 0m),
					inSprint.Sum(i => i.OriginalEstimateHours ?? 0m),
					sprint.Start, sprint.End, reference);
			}
			values[RagMetric.SprintProgress] = value;
		}

		if (needed.Contains(RagMetric.Margin))
		{
			var input = await loader.ProfitabilityInputAsync(project.StartDate > reference ? reference : project.StartDate, reference, cancellationToken);
			var figures = ProfitabilityCalculator.Compute(input).Projects.Where(p => p.ProjectId == project.Id).ToList();
			values[RagMetric.Margin] = RagCalculator.MarginPercent(figures.Sum(f => f.Revenue), figures.Sum(f => f.TotalCost));
		}

		if (needed.Contains(RagMetric.OverdueItems))
			values[RagMetric.OverdueItems] = items.Count(i => i.StateCategory != StateCategory.Done && i.SprintEnd is { } end && end < reference);

		return values;
	}

	private RagReportDto ToDto(Project project, DateOnly weekStart, DateOnly reference, RagReport? report, List<ItemState> items)
	{
		var computed = RagCalculator.Overall(items.Select(i => new RagFactorResult(i.Status, i.Factor.Weight, i.HasData)));
		if (report?.PublishedAt is not null)
			computed = report.ComputedStatus;
		var overridden = report?.OverrideReason is not null;
		return new RagReportDto
		{
			Id = report?.Id,
			ProjectId = project.Id,
			ProjectCode = project.Code,
			ProjectName = project.Name,
			ClientName = project.Client?.Name,
			ManagerName = project.ManagerPerson?.FullName,
			WeekStart = weekStart,
			ReferenceDate = reference,
			ComputedStatus = computed.ToString(),
			OverallStatus = (overridden ? report!.OverallStatus : computed).ToString(),
			IsOverridden = overridden,
			OverrideReason = report?.OverrideReason,
			Summary = report?.Summary,
			Achievements = report?.Achievements,
			Risks = report?.Risks,
			NextSteps = report?.NextSteps,
			AuthorName = report?.AuthorUser?.DisplayName,
			PublishedAt = report?.PublishedAt,
			PostId = report?.PostId,
			IsSaved = report is not null,
			CanEdit = CanEdit(project),
			Items = items.Select(i => new RagReportItemDto
			{
				FactorId = i.Factor.Id,
				FactorName = i.Factor.Name,
				FactorDescription = i.Factor.Description,
				Kind = i.Factor.Kind.ToString(),
				MetricCode = i.Factor.MetricCode?.ToString(),
				AmberThreshold = i.Factor.AmberThreshold,
				RedThreshold = i.Factor.RedThreshold,
				Weight = i.Factor.Weight,
				Status = i.Status.ToString(),
				Value = i.Value,
				HasData = i.HasData,
				Comment = i.Comment,
			}).ToList(),
		};
	}

	private static string StatusText(string status) => status switch
	{
		RagStatusCodes.Red => "rojo",
		RagStatusCodes.Amber => "ámbar",
		_ => "verde",
	};

	/// <summary>Wall post of a published RAG (markdown, no raw HTML).</summary>
	internal static string PostBody(RagReportDto report)
	{
		var es = CultureInfo.GetCultureInfo("es-AR");
		var sb = new StringBuilder();
		sb.Append("**RAG semanal ").Append(report.ProjectCode).Append(" · ").Append(report.ProjectName).Append("**: ")
			.Append(StatusText(report.OverallStatus).ToUpper(es)).AppendLine();
		sb.Append("Semana del ").Append(report.WeekStart.ToString("d/M/yyyy", es)).AppendLine();
		if (report.IsOverridden)
			sb.AppendLine().Append("Estado calculado: ").Append(StatusText(report.ComputedStatus)).Append(". Motivo del ajuste: ").Append(report.OverrideReason).AppendLine();
		sb.AppendLine();
		foreach (var item in report.Items)
		{
			sb.Append("- ").Append(item.FactorName).Append(": ").Append(item.HasData ? StatusText(item.Status) : "sin datos");
			if (item.Value is { } v)
				sb.Append(" (").Append(v.ToString(item.MetricCode == nameof(RagMetric.OverdueItems) ? "0" : "0.##", es)).Append(item.MetricCode == nameof(RagMetric.OverdueItems) ? ")" : " pp)");
			if (!string.IsNullOrWhiteSpace(item.Comment))
				sb.Append(". ").Append(item.Comment);
			sb.AppendLine();
		}
		Section(sb, "Resumen", report.Summary);
		Section(sb, "Logros", report.Achievements);
		Section(sb, "Riesgos", report.Risks);
		Section(sb, "Próximos pasos", report.NextSteps);
		return sb.ToString().TrimEnd();

		static void Section(StringBuilder sb, string title, string? text)
		{
			if (string.IsNullOrWhiteSpace(text))
				return;
			sb.AppendLine().Append("**").Append(title).AppendLine("**").AppendLine(text.Trim());
		}
	}

	private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
