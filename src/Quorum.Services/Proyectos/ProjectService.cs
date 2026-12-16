using FluentValidation;
using Quorum.Contracts.Comun;
using Quorum.Contracts.Errores;
using Quorum.Contracts.Proyectos;
using Quorum.Contracts.Seguridad;
using Quorum.Model.Clientes;
using Quorum.Model.Horas;
using Quorum.Model.Personas;
using Quorum.Model.Proyectos;
using Quorum.Model.Reportes;
using Quorum.Model.Tableros;
using Quorum.Services.Personas;
using Quorum.Services.Seguridad;

namespace Quorum.Services.Proyectos;

public static class ProjectAuditActions
{
	public const string ProjectSaved = "proyectos.guardado";
	public const string ProjectDeleted = "proyectos.eliminado";
	public const string AssignmentSaved = "proyectos.asignacionGuardada";
	public const string AssignmentDeleted = "proyectos.asignacionEliminada";
}

/// <summary>
/// Who sees and manages projects. Everything: Administrator and Finance (Reportes.Rentabilidad or Reportes.Costos, they need every project for
/// profitability). Anyone else: the projects they manage or where they are (or were) assigned. Editing needs Proyectos.Editar and assigning
/// needs Proyectos.Asignar, both on a project the user manages (the Administrator, on any project).
/// </summary>
public static class ProjectAccess
{
	public static bool SeesAll(ICurrentUser user) =>
		user.IsAdministrator || user.HasPermission(QuorumPermissions.Reportes.Rentabilidad) || user.HasPermission(QuorumPermissions.Reportes.Costos);

	public static IQueryable<Project> Visible(IQueryable<Project> projects, ICurrentUser user)
	{
		if (SeesAll(user))
			return projects;
		var me = user.PersonId;
		if (me is null)
			return projects.Where(_ => false);
		return projects.Where(p => p.ManagerPersonId == me || p.Assignments.Any(a => a.PersonId == me));
	}

	public static bool CanEdit(ICurrentUser user, Guid? managerPersonId) =>
		user.IsAdministrator || (user.HasPermission(QuorumPermissions.Proyectos.Editar) && managerPersonId is not null && managerPersonId == user.PersonId);

	public static bool CanAssign(ICurrentUser user, Guid? managerPersonId) =>
		user.IsAdministrator || (user.HasPermission(QuorumPermissions.Proyectos.Asignar) && managerPersonId is not null && managerPersonId == user.PersonId);
}

public interface IProjectService
{
	Task<PagedResult<ProjectListItemDto>> ListAsync(ProjectQuery query, CancellationToken cancellationToken = default);
	Task<ProjectDto> GetAsync(Guid id, CancellationToken cancellationToken = default);
	Task<ProjectDto> CreateAsync(SaveProjectRequest request, CancellationToken cancellationToken = default);
	Task<ProjectDto> UpdateAsync(Guid id, SaveProjectRequest request, CancellationToken cancellationToken = default);
	Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
	Task<IReadOnlyList<AssignmentDto>> AssignmentsAsync(Guid id, CancellationToken cancellationToken = default);
	Task<AssignmentDto> SaveAssignmentAsync(Guid id, Guid? assignmentId, SaveAssignmentRequest request, CancellationToken cancellationToken = default);
	Task DeleteAssignmentAsync(Guid id, Guid assignmentId, CancellationToken cancellationToken = default);
	Task<ProjectHoursSummaryDto> HoursSummaryAsync(Guid id, CancellationToken cancellationToken = default);
}

public sealed class SaveProjectRequestValidator : AbstractValidator<SaveProjectRequest>
{
	public SaveProjectRequestValidator()
	{
		RuleFor(x => x.Code).NotEmpty().MaximumLength(30).Matches("^[A-Za-z0-9._-]+$").WithMessage("El código solo admite letras, números, punto, guion y guion bajo.");
		RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
		RuleFor(x => x.Description).MaximumLength(4000);
		RuleFor(x => x.StartDate).NotEqual(default(DateOnly));
		RuleFor(x => x.EndDate).GreaterThanOrEqualTo(x => x.StartDate).When(x => x.EndDate is not null).WithMessage("El fin no puede ser anterior al inicio.");
		RuleFor(x => x.Status).Must(s => ProjectStatuses.All.Contains(s)).WithMessage("Estado inválido.");
		RuleFor(x => x.Currency).Must(Currencies.IsValid).WithMessage("Moneda inválida (código ISO de 3 letras).");
		RuleFor(x => x.BudgetHours).GreaterThanOrEqualTo(0).When(x => x.BudgetHours is not null);
		RuleFor(x => x.BudgetAmount).GreaterThanOrEqualTo(0).When(x => x.BudgetAmount is not null);
		RuleFor(x => x.Color).Matches("^#[0-9a-fA-F]{6}$").When(x => !string.IsNullOrWhiteSpace(x.Color)).WithMessage("Color inválido (#RRGGBB).");
		RuleFor(x => x.ClientId).NotNull().When(x => x.ContractId is not null).WithMessage("Para elegir un contrato elegí primero el cliente.");
	}
}

public sealed class SaveAssignmentRequestValidator : AbstractValidator<SaveAssignmentRequest>
{
	public SaveAssignmentRequestValidator()
	{
		RuleFor(x => x.PersonId).NotEmpty();
		RuleFor(x => x.From).NotEqual(default(DateOnly));
		RuleFor(x => x.To).GreaterThanOrEqualTo(x => x.From).When(x => x.To is not null).WithMessage("El hasta no puede ser anterior al desde.");
		RuleFor(x => x.SoldAllocationPercent).InclusiveBetween(0m, 100m);
		RuleFor(x => x.PlannedAllocationPercent).InclusiveBetween(0m, 100m);
		RuleFor(x => x.BillRateOverride).GreaterThanOrEqualTo(0).When(x => x.BillRateOverride is not null);
	}
}

public sealed class ProjectService(QuorumDbContext db, ICurrentUser currentUser, IAuditLogger audit, TimeProvider clock) : IProjectService
{
	private DateOnly Today => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

	public async Task<PagedResult<ProjectListItemDto>> ListAsync(ProjectQuery query, CancellationToken cancellationToken = default)
	{
		var today = Today;
		var projects = ProjectAccess.Visible(db.Set<Project>().AsNoTracking(), currentUser);
		if (!string.IsNullOrWhiteSpace(query.Status) && Enum.TryParse<ProjectStatus>(query.Status, out var status))
			projects = projects.Where(p => p.Status == status);
		else if (!query.IncludeClosed)
			projects = projects.Where(p => p.Status != ProjectStatus.Closed);
		if (query.ClientId is { } clientId)
			projects = projects.Where(p => p.ClientId == clientId);
		if (query.ManagerPersonId is { } managerId)
			projects = projects.Where(p => p.ManagerPersonId == managerId);
		if (query.Mine)
		{
			var me = currentUser.PersonId;
			projects = projects.Where(p => me != null && p.ManagerPersonId == me);
		}
		if (PagingExtensions.LikePattern(query.Search) is { } like)
			projects = projects.Where(p => EF.Functions.ILike(p.Code, like) || EF.Functions.ILike(p.Name, like)
				|| (p.Client != null && EF.Functions.ILike(p.Client.Name, like)));

		projects = (query.Sort, query.Desc) switch
		{
			("Name", false) => projects.OrderBy(p => p.Name),
			("Name", true) => projects.OrderByDescending(p => p.Name),
			("StartDate", false) => projects.OrderBy(p => p.StartDate),
			("StartDate", true) => projects.OrderByDescending(p => p.StartDate),
			("Status", false) => projects.OrderBy(p => p.Status).ThenBy(p => p.Code),
			("Status", true) => projects.OrderByDescending(p => p.Status).ThenBy(p => p.Code),
			("Client", false) => projects.OrderBy(p => p.Client!.Name).ThenBy(p => p.Code),
			("Client", true) => projects.OrderByDescending(p => p.Client!.Name).ThenBy(p => p.Code),
			(_, true) => projects.OrderByDescending(p => p.Code),
			_ => projects.OrderBy(p => p.Code),
		};

		var total = await projects.CountAsync(cancellationToken);
		var rows = await projects.Skip(query.Skip).Take(query.SafePageSize)
			.Select(p => new
			{
				p.Id, p.Code, p.Name, p.Status, p.Color, p.ClientId,
				ClientName = p.Client != null ? p.Client.Name : null,
				p.ManagerPersonId,
				ManagerName = p.ManagerPerson != null ? p.ManagerPerson.FirstName + " " + p.ManagerPerson.LastName : null,
				p.IsInternal, p.IsBillable, p.StartDate, p.EndDate, p.BudgetHours,
				Loaded = db.Set<TimeEntry>().Where(e => e.ProjectId == p.Id).Sum(e => (decimal?)e.Hours) ?? 0m,
				Assigned = p.Assignments.Where(a => a.From <= today && (a.To == null || a.To >= today)).Select(a => a.PersonId).Distinct().Count(),
				Rag = db.Set<RagReport>().Where(r => r.ProjectId == p.Id).OrderByDescending(r => r.WeekStart).ThenByDescending(r => r.CreatedAt)
					.Select(r => new { r.OverallStatus, r.WeekStart }).FirstOrDefault(),
			})
			.ToListAsync(cancellationToken);
		var items = rows.Select(p => new ProjectListItemDto(p.Id, p.Code, p.Name, p.Status.ToString(), p.Color, p.ClientId, p.ClientName, p.ManagerPersonId,
			p.ManagerName, p.IsInternal, p.IsBillable, p.StartDate, p.EndDate, p.BudgetHours, p.Loaded, p.Assigned, p.Rag?.OverallStatus.ToString(), p.Rag?.WeekStart)).ToList();
		return new PagedResult<ProjectListItemDto>(items, total, query.SafePage, query.SafePageSize);
	}

	public async Task<ProjectDto> GetAsync(Guid id, CancellationToken cancellationToken = default)
	{
		var project = await VisibleProjectAsync(id, cancellationToken);
		var rag = await db.Set<RagReport>().AsNoTracking().Where(r => r.ProjectId == id).OrderByDescending(r => r.WeekStart).ThenByDescending(r => r.CreatedAt)
			.Select(r => new { r.OverallStatus, r.WeekStart }).FirstOrDefaultAsync(cancellationToken);
		return new ProjectDto
		{
			Id = project.Id,
			Code = project.Code,
			Name = project.Name,
			Description = project.Description,
			ClientId = project.ClientId,
			ClientName = project.Client?.Name,
			ContractId = project.ContractId,
			ContractName = project.Contract?.Name,
			ContractBillingMode = project.Contract?.BillingMode.ToString(),
			ManagerPersonId = project.ManagerPersonId,
			ManagerName = project.ManagerPerson?.FullName,
			StartDate = project.StartDate,
			EndDate = project.EndDate,
			Status = project.Status.ToString(),
			IsInternal = project.IsInternal,
			IsBillable = project.IsBillable,
			BudgetHours = project.BudgetHours,
			BudgetAmount = project.BudgetAmount,
			Currency = project.Currency,
			Color = project.Color,
			LatestRag = rag?.OverallStatus.ToString(),
			LatestRagWeek = rag?.WeekStart,
			CanEdit = ProjectAccess.CanEdit(currentUser, project.ManagerPersonId),
			CanAssign = ProjectAccess.CanAssign(currentUser, project.ManagerPersonId),
		};
	}

	public async Task<ProjectDto> CreateAsync(SaveProjectRequest request, CancellationToken cancellationToken = default)
	{
		var project = new Project();
		// A manager who creates a project without choosing who manages it, manages it.
		if (request.ManagerPersonId is null && !currentUser.IsAdministrator)
			request.ManagerPersonId = currentUser.PersonId;
		await ApplyAsync(project, request, cancellationToken);
		db.Add(project);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(ProjectAuditActions.ProjectSaved, nameof(Project), project.Id.ToString(), request, cancellationToken);
		return await GetAsync(project.Id, cancellationToken);
	}

	public async Task<ProjectDto> UpdateAsync(Guid id, SaveProjectRequest request, CancellationToken cancellationToken = default)
	{
		var project = await db.Set<Project>().FirstOrDefaultAsync(p => p.Id == id, cancellationToken) ?? throw NotFound();
		if (!ProjectAccess.CanEdit(currentUser, project.ManagerPersonId))
			throw new ForbiddenException("Solo el gestor del proyecto o un administrador pueden editarlo.");
		await ApplyAsync(project, request, cancellationToken);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(ProjectAuditActions.ProjectSaved, nameof(Project), project.Id.ToString(), request, cancellationToken);
		return await GetAsync(project.Id, cancellationToken);
	}

	private async Task ApplyAsync(Project project, SaveProjectRequest request, CancellationToken cancellationToken)
	{
		var code = request.Code.Trim().ToUpperInvariant();
		if (await db.Set<Project>().AnyAsync(p => p.Id != project.Id && p.Code.ToUpper() == code, cancellationToken))
			throw new QuorumException(ErrorCodes.Projects.DuplicateCode, "Ya existe un proyecto con ese código.");
		if (request.ClientId is { } clientId && !await db.Set<Client>().AnyAsync(c => c.Id == clientId, cancellationToken))
			throw new ValidationRuleException("El cliente no existe.");
		if (request.ContractId is { } contractId
			&& !await db.Set<Contract>().AnyAsync(k => k.Id == contractId && k.ClientId == request.ClientId, cancellationToken))
			throw new QuorumException(ErrorCodes.Projects.ContractMismatch, "El contrato no pertenece al cliente elegido.", 400);
		if (request.ManagerPersonId is { } managerId && !await db.Set<Person>().AnyAsync(p => p.Id == managerId, cancellationToken))
			throw new ValidationRuleException("El gestor no existe.");

		project.Code = code;
		project.Name = request.Name.Trim();
		project.Description = PersonService.Clean(request.Description);
		project.ClientId = request.ClientId;
		project.ContractId = request.ContractId;
		project.ManagerPersonId = request.ManagerPersonId;
		project.StartDate = request.StartDate;
		project.EndDate = request.EndDate;
		project.Status = Enum.Parse<ProjectStatus>(request.Status);
		project.IsInternal = request.IsInternal;
		project.IsBillable = request.IsBillable;
		project.BudgetHours = request.BudgetHours;
		project.BudgetAmount = request.BudgetAmount;
		project.Currency = request.Currency.ToUpperInvariant();
		project.Color = PersonService.Clean(request.Color);
	}

	public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
	{
		var project = await db.Set<Project>().FirstOrDefaultAsync(p => p.Id == id, cancellationToken) ?? throw NotFound();
		if (!ProjectAccess.CanEdit(currentUser, project.ManagerPersonId))
			throw new ForbiddenException("Solo el gestor del proyecto o un administrador pueden eliminarlo.");
		if (await db.Set<TimeEntry>().AnyAsync(e => e.ProjectId == id, cancellationToken)
			|| await db.Set<WorkItem>().AnyAsync(w => w.ProjectId == id, cancellationToken)
			|| await db.Set<RagReport>().AnyAsync(r => r.ProjectId == id, cancellationToken))
			throw InUse();
		db.Remove(project);
		try
		{
			await db.SaveChangesAsync(cancellationToken);
		}
		catch (DbUpdateException)
		{
			throw InUse();
		}
		await audit.LogAsync(ProjectAuditActions.ProjectDeleted, nameof(Project), id.ToString(), new { project.Code, project.Name }, cancellationToken);
	}

	public async Task<IReadOnlyList<AssignmentDto>> AssignmentsAsync(Guid id, CancellationToken cancellationToken = default)
	{
		await VisibleProjectAsync(id, cancellationToken);
		var today = Today;
		var rows = await db.Set<ProjectAssignment>().AsNoTracking().Where(a => a.ProjectId == id)
			.OrderBy(a => a.Person.LastName).ThenBy(a => a.Person.FirstName).ThenByDescending(a => a.From)
			.Select(a => new
			{
				a.Id, a.PersonId,
				PersonName = a.Person.FirstName + " " + a.Person.LastName,
				a.JobRoleId,
				JobRoleName = a.JobRole != null ? a.JobRole.Name : a.Person.JobRole.Name,
				a.From, a.To, a.SoldAllocationPercent, a.PlannedAllocationPercent, a.BillRateOverride,
				Loaded = db.Set<TimeEntry>().Where(e => e.ProjectId == id && e.PersonId == a.PersonId && e.Date >= a.From && (a.To == null || e.Date <= a.To))
					.Sum(e => (decimal?)e.Hours) ?? 0m,
			})
			.ToListAsync(cancellationToken);
		return rows.Select(a => new AssignmentDto(a.Id, a.PersonId, a.PersonName, a.JobRoleId, a.JobRoleName, a.From, a.To, a.SoldAllocationPercent,
			a.PlannedAllocationPercent, a.BillRateOverride, Periods.IsCurrent(a.From, a.To, today), a.Loaded)).ToList();
	}

	public async Task<AssignmentDto> SaveAssignmentAsync(Guid id, Guid? assignmentId, SaveAssignmentRequest request, CancellationToken cancellationToken = default)
	{
		var project = await db.Set<Project>().AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, cancellationToken) ?? throw NotFound();
		if (!ProjectAccess.CanAssign(currentUser, project.ManagerPersonId))
			throw new ForbiddenException("Solo el gestor del proyecto o un administrador pueden asignar personas.");
		var person = await db.Set<Person>().AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.PersonId, cancellationToken)
			?? throw new ValidationRuleException("La persona no existe.");
		if (request.JobRoleId is { } roleId && !await db.Set<JobRole>().AnyAsync(r => r.Id == roleId, cancellationToken))
			throw new ValidationRuleException("El rol no existe.");
		var others = await db.Set<ProjectAssignment>().AsNoTracking()
			.Where(a => a.ProjectId == id && a.PersonId == request.PersonId && a.Id != assignmentId)
			.Select(a => new { a.From, a.To }).ToListAsync(cancellationToken);
		if (others.Any(o => Periods.Overlap(o.From, o.To, request.From, request.To)))
			throw new QuorumException(ErrorCodes.Projects.OverlappingAssignment, "La persona ya está asignada al proyecto en ese período.");

		var assignment = assignmentId is { } existing
			? await db.Set<ProjectAssignment>().FirstOrDefaultAsync(a => a.Id == existing && a.ProjectId == id, cancellationToken) ?? throw new NotFoundException("No se encontró la asignación.")
			: db.Add(new ProjectAssignment { ProjectId = id }).Entity;
		assignment.PersonId = request.PersonId;
		assignment.JobRoleId = request.JobRoleId ?? person.JobRoleId;
		assignment.From = request.From;
		assignment.To = request.To;
		assignment.SoldAllocationPercent = request.SoldAllocationPercent;
		assignment.PlannedAllocationPercent = request.PlannedAllocationPercent;
		assignment.BillRateOverride = request.BillRateOverride;
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(ProjectAuditActions.AssignmentSaved, nameof(ProjectAssignment), assignment.Id.ToString(), new { ProjectId = id, request.PersonId, request.From, request.To,
			request.SoldAllocationPercent, request.PlannedAllocationPercent, request.BillRateOverride }, cancellationToken);
		return (await AssignmentsAsync(id, cancellationToken)).First(a => a.Id == assignment.Id);
	}

	public async Task DeleteAssignmentAsync(Guid id, Guid assignmentId, CancellationToken cancellationToken = default)
	{
		var project = await db.Set<Project>().AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, cancellationToken) ?? throw NotFound();
		if (!ProjectAccess.CanAssign(currentUser, project.ManagerPersonId))
			throw new ForbiddenException("Solo el gestor del proyecto o un administrador pueden quitar asignaciones.");
		var assignment = await db.Set<ProjectAssignment>().FirstOrDefaultAsync(a => a.Id == assignmentId && a.ProjectId == id, cancellationToken)
			?? throw new NotFoundException("No se encontró la asignación.");
		db.Remove(assignment);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(ProjectAuditActions.AssignmentDeleted, nameof(ProjectAssignment), assignmentId.ToString(), new { ProjectId = id, assignment.PersonId }, cancellationToken);
	}

	public async Task<ProjectHoursSummaryDto> HoursSummaryAsync(Guid id, CancellationToken cancellationToken = default)
	{
		var project = await VisibleProjectAsync(id, cancellationToken);
		var entries = db.Set<TimeEntry>().AsNoTracking().Where(e => e.ProjectId == id);
		var byMonth = await entries.GroupBy(e => new { e.Date.Year, e.Date.Month })
			.Select(g => new { g.Key.Year, g.Key.Month, Hours = g.Sum(e => e.Hours), Billable = g.Sum(e => e.IsBillable ? e.Hours : 0m) })
			.ToListAsync(cancellationToken);
		var byPerson = await entries.GroupBy(e => new { e.PersonId, e.Person.FirstName, e.Person.LastName })
			.Select(g => new { g.Key.PersonId, Name = g.Key.FirstName + " " + g.Key.LastName, Hours = g.Sum(e => e.Hours), Billable = g.Sum(e => e.IsBillable ? e.Hours : 0m) })
			.ToListAsync(cancellationToken);
		var range = await entries.GroupBy(_ => 1).Select(g => new { First = g.Min(e => e.Date), Last = g.Max(e => e.Date) }).FirstOrDefaultAsync(cancellationToken);
		return ProjectHoursCalculator.Summarize(project.BudgetHours,
			byMonth.Select(m => new HoursByMonthDto(m.Year, m.Month, m.Hours, m.Billable)),
			byPerson.Select(p => new HoursByPersonDto(p.PersonId, p.Name, p.Hours, p.Billable)),
			range?.First, range?.Last);
	}

	private async Task<Project> VisibleProjectAsync(Guid id, CancellationToken cancellationToken)
	{
		var project = await ProjectAccess.Visible(db.Set<Project>().AsNoTracking(), currentUser)
			.Include(p => p.Client).Include(p => p.Contract).Include(p => p.ManagerPerson)
			.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
		if (project is not null)
			return project;
		if (await db.Set<Project>().AnyAsync(p => p.Id == id, cancellationToken))
			throw new ForbiddenException("No participás de este proyecto.");
		throw NotFound();
	}

	private static NotFoundException NotFound() => new("No se encontró el proyecto.");

	private static QuorumException InUse() =>
		new(ErrorCodes.Projects.HasTimeEntries, "El proyecto tiene horas, tareas o reportes: cerralo en lugar de eliminarlo.");
}

/// <summary>Pure hours summary (unit tested).</summary>
public static class ProjectHoursCalculator
{
	public static ProjectHoursSummaryDto Summarize(decimal? budgetHours, IEnumerable<HoursByMonthDto> byMonth, IEnumerable<HoursByPersonDto> byPerson, DateOnly? first, DateOnly? last)
	{
		var months = byMonth.OrderBy(m => m.Year).ThenBy(m => m.Month).ToList();
		var loaded = months.Sum(m => m.Hours);
		return new ProjectHoursSummaryDto
		{
			BudgetHours = budgetHours,
			LoadedHours = loaded,
			BillableHours = months.Sum(m => m.BillableHours),
			ConsumedPercent = budgetHours is > 0 ? Math.Round(loaded / budgetHours.Value * 100m, 1, MidpointRounding.AwayFromZero) : null,
			RemainingHours = budgetHours is { } b ? b - loaded : null,
			FirstEntry = first,
			LastEntry = last,
			ByMonth = months,
			ByPerson = byPerson.OrderByDescending(p => p.Hours).ThenBy(p => p.PersonName).ToList(),
		};
	}
}
