using System.Security.Cryptography;
using FluentValidation;
using Quorum.Contracts.Comun;
using Quorum.Contracts.Errores;
using Quorum.Contracts.Personas;
using Quorum.Model.Personas;
using Quorum.Model.Proyectos;
using Quorum.Model.Seguridad;
using Quorum.Model.Sistema;
using Quorum.Services.Seguridad;

namespace Quorum.Services.Personas;

/// <summary>Audit actions of the People module.</summary>
public static class PeopleAuditActions
{
	public const string PersonCreated = "personas.creada";
	public const string PersonUpdated = "personas.modificada";
	public const string CostRateSaved = "personas.costoGuardado";
	public const string CostRateDeleted = "personas.costoEliminado";
	public const string ExternalAccountSaved = "personas.cuentaExternaGuardada";
	public const string ExternalAccountDeleted = "personas.cuentaExternaEliminada";
	public const string AvatarChanged = "personas.avatarCambiado";
	public const string ProfileUpdated = "personas.perfilModificado";
	public const string CatalogSaved = "personas.catalogoGuardado";
	public const string CatalogDeleted = "personas.catalogoEliminado";
	public const string TeamSaved = "personas.equipoGuardado";
	public const string TeamDeleted = "personas.equipoEliminado";
	public const string TeamMemberSaved = "personas.miembroGuardado";
	public const string TeamMemberDeleted = "personas.miembroEliminado";
}

public interface IPersonService
{
	Task<PagedResult<PersonListItemDto>> ListAsync(PersonQuery query, CancellationToken cancellationToken = default);
	Task<PersonDto> GetAsync(Guid id, CancellationToken cancellationToken = default);
	Task<PersonDto> CreateAsync(SavePersonRequest request, CancellationToken cancellationToken = default);
	Task<PersonDto> UpdateAsync(Guid id, SavePersonRequest request, CancellationToken cancellationToken = default);
	Task<IReadOnlyList<PersonAssignmentDto>> AssignmentsAsync(Guid id, CancellationToken cancellationToken = default);
	Task<IReadOnlyList<PersonCostRateDto>> CostRatesAsync(Guid id, CancellationToken cancellationToken = default);
	Task<PersonCostRateDto> SaveCostRateAsync(Guid id, Guid? rateId, SaveCostRateRequest request, CancellationToken cancellationToken = default);
	Task DeleteCostRateAsync(Guid id, Guid rateId, CancellationToken cancellationToken = default);
	Task<ExternalAccountDto> SaveExternalAccountAsync(Guid id, Guid? accountId, SaveExternalAccountRequest request, CancellationToken cancellationToken = default);
	Task DeleteExternalAccountAsync(Guid id, Guid accountId, CancellationToken cancellationToken = default);
	Task<IReadOnlyList<OrgChartNodeDto>> OrgChartAsync(CancellationToken cancellationToken = default);
	Task<AvatarDto> GetAvatarAsync(Guid id, CancellationToken cancellationToken = default);
	Task SetAvatarAsync(Guid id, AvatarDto request, CancellationToken cancellationToken = default);
	Task DeleteAvatarAsync(Guid id, CancellationToken cancellationToken = default);
	Task<ProfileDto> ProfileAsync(CancellationToken cancellationToken = default);
	Task<ProfileDto> UpdateProfileAsync(UpdateProfileRequest request, CancellationToken cancellationToken = default);
	Task<AvatarDto> GetProfileAvatarAsync(CancellationToken cancellationToken = default);
	Task SetProfileAvatarAsync(AvatarDto request, CancellationToken cancellationToken = default);
	Task DeleteProfileAvatarAsync(CancellationToken cancellationToken = default);
}

public sealed class SavePersonRequestValidator : AbstractValidator<SavePersonRequest>
{
	public SavePersonRequestValidator()
	{
		RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
		RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
		RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(200);
		RuleFor(x => x.Phone).MaximumLength(50);
		RuleFor(x => x.DocumentNumber).MaximumLength(30);
		RuleFor(x => x.ExternalCompany).MaximumLength(200);
		RuleFor(x => x.Province).MaximumLength(100);
		RuleFor(x => x.Location).MaximumLength(200);
		RuleFor(x => x.JobRoleId).NotEmpty();
		RuleFor(x => x.HireDate).NotEqual(default(DateOnly));
		RuleFor(x => x.TerminationDate).GreaterThanOrEqualTo(x => x.HireDate).When(x => x.TerminationDate is not null)
			.WithMessage("El egreso no puede ser anterior al ingreso.");
		RuleFor(x => x.WorkdayHours).InclusiveBetween(0.5m, 24m).When(x => x.WorkdayHours is not null);
		RuleFor(x => x.BirthDate).LessThan(x => x.HireDate).When(x => x.BirthDate is not null)
			.WithMessage("La fecha de nacimiento tiene que ser anterior al ingreso.");
	}
}

public sealed class SaveCostRateRequestValidator : AbstractValidator<SaveCostRateRequest>
{
	public SaveCostRateRequestValidator()
	{
		RuleFor(x => x.ValidFrom).NotEqual(default(DateOnly));
		RuleFor(x => x.MonthlyCost).GreaterThanOrEqualTo(0);
		RuleFor(x => x.Currency).Must(Currencies.IsValid).WithMessage("Moneda inválida (código ISO de 3 letras).");
		RuleFor(x => x.MonthlyHours).InclusiveBetween(0m, 744m).When(x => x.MonthlyHours is not null);
	}
}

public sealed class SaveExternalAccountRequestValidator : AbstractValidator<SaveExternalAccountRequest>
{
	public SaveExternalAccountRequestValidator()
	{
		RuleFor(x => x.Provider).Must(p => ExternalProviders.All.Contains(p)).WithMessage("Proveedor inválido.");
		RuleFor(x => x.ExternalId).NotEmpty().MaximumLength(200);
		RuleFor(x => x.DisplayName).MaximumLength(200);
		RuleFor(x => x.Email).EmailAddress().MaximumLength(200).When(x => !string.IsNullOrWhiteSpace(x.Email));
	}
}

public sealed class UpdateProfileRequestValidator : AbstractValidator<UpdateProfileRequest>
{
	public UpdateProfileRequestValidator()
	{
		RuleFor(x => x.Phone).MaximumLength(50);
		RuleFor(x => x.Location).MaximumLength(200);
	}
}

public sealed class PersonService(
	QuorumDbContext db,
	ICurrentUser currentUser,
	IVisibilityService visibility,
	IAuditLogger audit,
	TimeProvider clock) : IPersonService
{
	private DateOnly Today => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

	public async Task<PagedResult<PersonListItemDto>> ListAsync(PersonQuery query, CancellationToken cancellationToken = default)
	{
		var today = Today;
		var people = await VisiblePeopleAsync(cancellationToken);
		if (query.Active is { } active)
			people = people.Where(p => p.IsActive == active);
		if (query.External is { } external)
			people = people.Where(p => p.IsExternal == external);
		if (query.JobRoleId is { } roleId)
			people = people.Where(p => p.JobRoleId == roleId);
		if (query.TeamId is { } teamId)
			people = people.Where(p => db.Set<TeamMember>().Any(m => m.TeamId == teamId && m.PersonId == p.Id && m.From <= today && (m.To == null || m.To >= today)));
		if (PagingExtensions.LikePattern(query.Search) is { } like)
			people = people.Where(p => EF.Functions.ILike(p.FirstName + " " + p.LastName, like) || EF.Functions.ILike(p.Email, like)
				|| EF.Functions.ILike(p.JobRole.Name, like) || (p.ExternalCompany != null && EF.Functions.ILike(p.ExternalCompany, like)));

		people = (query.Sort, query.Desc) switch
		{
			("Email", false) => people.OrderBy(p => p.Email),
			("Email", true) => people.OrderByDescending(p => p.Email),
			("JobRole", false) => people.OrderBy(p => p.JobRole.Name).ThenBy(p => p.LastName),
			("JobRole", true) => people.OrderByDescending(p => p.JobRole.Name).ThenBy(p => p.LastName),
			("HireDate", false) => people.OrderBy(p => p.HireDate),
			("HireDate", true) => people.OrderByDescending(p => p.HireDate),
			(_, true) => people.OrderByDescending(p => p.LastName).ThenByDescending(p => p.FirstName),
			_ => people.OrderBy(p => p.LastName).ThenBy(p => p.FirstName),
		};

		return await people
			.Select(p => new PersonListItemDto(
				p.Id,
				p.FirstName + " " + p.LastName,
				p.Email,
				p.Phone,
				p.JobRole.Name,
				p.JobRole.Color,
				p.Seniority != null ? p.Seniority.Name : null,
				p.Manager != null ? p.Manager.FirstName + " " + p.Manager.LastName : null,
				p.IsExternal,
				p.ExternalCompany,
				p.IsActive,
				p.AvatarFileId != null,
				db.Set<TeamMember>().Where(m => m.PersonId == p.Id && m.From <= today && (m.To == null || m.To >= today)).Select(m => m.Team.Name).ToList()))
			.ToPagedResultAsync(query, cancellationToken);
	}

	public async Task<PersonDto> GetAsync(Guid id, CancellationToken cancellationToken = default)
	{
		await EnsureVisibleAsync(id, cancellationToken);
		var today = Today;
		var person = await db.Set<Person>().AsNoTracking()
			.Include(p => p.JobRole).Include(p => p.Seniority).Include(p => p.Manager).Include(p => p.ExternalAccounts)
			.FirstOrDefaultAsync(p => p.Id == id, cancellationToken) ?? throw NotFound();
		var teams = await db.Set<TeamMember>().AsNoTracking().Where(m => m.PersonId == id)
			.OrderByDescending(m => m.From)
			.Select(m => new PersonTeamDto(m.Id, m.TeamId, m.Team.Name, m.From, m.To, m.Team.LeadPersonId == id))
			.ToListAsync(cancellationToken);
		var user = await db.Set<User>().AsNoTracking().Where(u => u.PersonId == id)
			.Select(u => new LinkedUserDto(u.Id, u.UserName, u.IsActive, u.LastLoginAt))
			.FirstOrDefaultAsync(cancellationToken);
		var reports = await db.Set<Person>().CountAsync(p => p.ManagerId == id && p.IsActive, cancellationToken);

		return new PersonDto
		{
			Id = person.Id,
			FirstName = person.FirstName,
			LastName = person.LastName,
			FullName = person.FullName,
			Email = person.Email,
			Phone = person.Phone,
			DocumentNumber = person.DocumentNumber,
			BirthDate = person.BirthDate,
			HireDate = person.HireDate,
			TerminationDate = person.TerminationDate,
			IsExternal = person.IsExternal,
			ExternalCompany = person.ExternalCompany,
			Province = person.Province,
			Location = person.Location,
			JobRoleId = person.JobRoleId,
			JobRoleName = person.JobRole.Name,
			SeniorityId = person.SeniorityId,
			SeniorityName = person.Seniority?.Name,
			ManagerId = person.ManagerId,
			ManagerName = person.Manager?.FullName,
			WorkdayHours = person.WorkdayHours,
			IsActive = person.IsActive,
			HasAvatar = person.AvatarFileId is not null,
			DirectReports = reports,
			Teams = teams.Select(t => t with { IsLead = t.IsLead && Periods.IsCurrent(t.From, t.To, today) }).ToList(),
			ExternalAccounts = person.ExternalAccounts.OrderBy(a => a.Provider).ThenBy(a => a.ExternalId)
				.Select(a => new ExternalAccountDto(a.Id, a.Provider.ToString(), a.ExternalId, a.DisplayName, a.Email)).ToList(),
			LinkedUser = user,
			CanEdit = PeopleAccess.CanEdit(currentUser),
			CanSeeCosts = PeopleAccess.CanSeeCosts(currentUser),
			CanEditCosts = PeopleAccess.CanEditCosts(currentUser),
		};
	}

	public async Task<PersonDto> CreateAsync(SavePersonRequest request, CancellationToken cancellationToken = default)
	{
		var person = new Person();
		await ApplyAsync(person, request, cancellationToken);
		db.Add(person);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(PeopleAuditActions.PersonCreated, nameof(Person), person.Id.ToString(), new { person.FirstName, person.LastName, person.Email }, cancellationToken);
		return await GetAsync(person.Id, cancellationToken);
	}

	public async Task<PersonDto> UpdateAsync(Guid id, SavePersonRequest request, CancellationToken cancellationToken = default)
	{
		var person = await db.Set<Person>().FirstOrDefaultAsync(p => p.Id == id, cancellationToken) ?? throw NotFound();
		await ApplyAsync(person, request, cancellationToken);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(PeopleAuditActions.PersonUpdated, nameof(Person), id.ToString(), request, cancellationToken);
		return await GetAsync(id, cancellationToken);
	}

	private async Task ApplyAsync(Person person, SavePersonRequest request, CancellationToken cancellationToken)
	{
		var email = request.Email.Trim();
		if (await db.Set<Person>().AnyAsync(p => p.Id != person.Id && p.IsActive && p.Email.ToLower() == email.ToLower(), cancellationToken))
			throw new QuorumException(ErrorCodes.People.DuplicateEmail, "Ya hay otra persona activa con ese correo.");
		if (!await db.Set<JobRole>().AnyAsync(r => r.Id == request.JobRoleId, cancellationToken))
			throw new ValidationRuleException("El rol no existe.");
		if (request.SeniorityId is { } seniorityId && !await db.Set<Seniority>().AnyAsync(s => s.Id == seniorityId, cancellationToken))
			throw new ValidationRuleException("La seniority no existe.");
		if (request.ManagerId is { } managerId)
		{
			if (managerId == person.Id)
				throw new QuorumException(ErrorCodes.People.SelfManager, "Una persona no puede reportarse a sí misma.", 400);
			if (!await db.Set<Person>().AnyAsync(p => p.Id == managerId, cancellationToken))
				throw new ValidationRuleException("El responsable no existe.");
			var managers = await db.Set<Person>().AsNoTracking().Where(p => p.ManagerId != null)
				.Select(p => new { p.Id, p.ManagerId }).ToDictionaryAsync(p => p.Id, p => p.ManagerId, cancellationToken);
			if (ManagerHierarchy.CreatesCycle(person.Id, managerId, managers))
				throw new QuorumException(ErrorCodes.People.ManagerCycle, "El responsable elegido reporta (directa o indirectamente) a esta persona: se formaría un ciclo.", 400);
		}

		person.FirstName = request.FirstName.Trim();
		person.LastName = request.LastName.Trim();
		person.Email = email;
		person.Phone = Clean(request.Phone);
		person.DocumentNumber = Clean(request.DocumentNumber);
		person.BirthDate = request.BirthDate;
		person.HireDate = request.HireDate;
		person.TerminationDate = request.TerminationDate;
		person.IsExternal = request.IsExternal;
		person.ExternalCompany = request.IsExternal ? Clean(request.ExternalCompany) : null;
		person.Province = Clean(request.Province);
		person.Location = Clean(request.Location);
		person.JobRoleId = request.JobRoleId;
		person.SeniorityId = request.SeniorityId;
		person.ManagerId = request.ManagerId;
		person.WorkdayHours = request.WorkdayHours;
		person.IsActive = request.IsActive;
	}

	public async Task<IReadOnlyList<PersonAssignmentDto>> AssignmentsAsync(Guid id, CancellationToken cancellationToken = default)
	{
		await EnsureVisibleAsync(id, cancellationToken);
		return await AssignmentsOfAsync(id, cancellationToken);
	}

	private async Task<List<PersonAssignmentDto>> AssignmentsOfAsync(Guid personId, CancellationToken cancellationToken)
	{
		var today = Today;
		var rows = await db.Set<ProjectAssignment>().AsNoTracking().Where(a => a.PersonId == personId)
			.OrderByDescending(a => a.From)
			.Select(a => new
			{
				a.Id,
				a.ProjectId,
				a.Project.Code,
				a.Project.Name,
				a.Project.Status,
				ClientName = a.Project.Client != null ? a.Project.Client.Name : null,
				JobRoleName = a.JobRole != null ? a.JobRole.Name : null,
				a.From,
				a.To,
				a.SoldAllocationPercent,
				a.PlannedAllocationPercent,
			})
			.ToListAsync(cancellationToken);
		return rows.Select(a => new PersonAssignmentDto(a.Id, a.ProjectId, a.Code, a.Name, a.Status.ToString(), a.ClientName, a.JobRoleName, a.From, a.To,
			a.SoldAllocationPercent, a.PlannedAllocationPercent, Periods.IsCurrent(a.From, a.To, today))).ToList();
	}

	public async Task<IReadOnlyList<PersonCostRateDto>> CostRatesAsync(Guid id, CancellationToken cancellationToken = default)
	{
		EnsureCosts(edit: false);
		await EnsureVisibleAsync(id, cancellationToken);
		var rates = await db.Set<PersonCostRate>().AsNoTracking().Where(r => r.PersonId == id).ToListAsync(cancellationToken);
		return CostRateTimeline.Build(rates, r => r.ValidFrom, Today)
			.Select(x => new PersonCostRateDto(x.Rate.Id, x.Rate.ValidFrom, x.ValidTo, x.Rate.MonthlyCost, x.Rate.Currency, x.Rate.MonthlyHours, x.Rate.HourlyCost, x.IsCurrent))
			.ToList();
	}

	public async Task<PersonCostRateDto> SaveCostRateAsync(Guid id, Guid? rateId, SaveCostRateRequest request, CancellationToken cancellationToken = default)
	{
		EnsureCosts(edit: true);
		await EnsureVisibleAsync(id, cancellationToken);
		var person = await db.Set<Person>().AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, cancellationToken) ?? throw NotFound();
		if (await db.Set<PersonCostRate>().AnyAsync(r => r.PersonId == id && r.ValidFrom == request.ValidFrom && r.Id != rateId, cancellationToken))
			throw new QuorumException(ErrorCodes.People.DuplicateCostRate, "Ya hay un costo vigente desde esa fecha.");

		PersonCostRate rate;
		if (rateId is { } existing)
			rate = await db.Set<PersonCostRate>().FirstOrDefaultAsync(r => r.Id == existing && r.PersonId == id, cancellationToken) ?? throw NotFound("No se encontró el costo.");
		else
		{
			rate = new PersonCostRate { PersonId = id };
			db.Add(rate);
		}
		rate.ValidFrom = request.ValidFrom;
		rate.MonthlyCost = request.MonthlyCost;
		rate.Currency = request.Currency.ToUpperInvariant();
		rate.MonthlyHours = request.MonthlyHours ?? 0m;
		var workday = person.WorkdayHours ?? await db.Set<CompanyProfile>().AsNoTracking().Select(c => (decimal?)c.WorkdayHours).FirstOrDefaultAsync(cancellationToken) ?? 8m;
		CostoHoraCalculo.Completar(rate, workday);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(PeopleAuditActions.CostRateSaved, nameof(PersonCostRate), rate.Id.ToString(),
			new { PersonId = id, rate.ValidFrom, rate.MonthlyCost, rate.Currency, rate.MonthlyHours }, cancellationToken);
		return (await CostRatesAsync(id, cancellationToken)).First(r => r.Id == rate.Id);
	}

	public async Task DeleteCostRateAsync(Guid id, Guid rateId, CancellationToken cancellationToken = default)
	{
		EnsureCosts(edit: true);
		await EnsureVisibleAsync(id, cancellationToken);
		var rate = await db.Set<PersonCostRate>().FirstOrDefaultAsync(r => r.Id == rateId && r.PersonId == id, cancellationToken) ?? throw NotFound("No se encontró el costo.");
		db.Remove(rate);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(PeopleAuditActions.CostRateDeleted, nameof(PersonCostRate), rateId.ToString(), new { PersonId = id, rate.ValidFrom, rate.MonthlyCost }, cancellationToken);
	}

	public async Task<ExternalAccountDto> SaveExternalAccountAsync(Guid id, Guid? accountId, SaveExternalAccountRequest request, CancellationToken cancellationToken = default)
	{
		if (!await db.Set<Person>().AnyAsync(p => p.Id == id, cancellationToken))
			throw NotFound();
		var provider = Enum.Parse<ExternalProvider>(request.Provider);
		var externalId = request.ExternalId.Trim();
		if (await db.Set<PersonExternalAccount>().AnyAsync(a => a.Provider == provider && a.ExternalId == externalId && a.Id != accountId, cancellationToken))
			throw new QuorumException(ErrorCodes.People.DuplicateExternalAccount, "Esa cuenta externa ya está vinculada a una persona.");

		PersonExternalAccount account;
		if (accountId is { } existing)
			account = await db.Set<PersonExternalAccount>().FirstOrDefaultAsync(a => a.Id == existing && a.PersonId == id, cancellationToken) ?? throw NotFound("No se encontró la cuenta.");
		else
		{
			account = new PersonExternalAccount { PersonId = id };
			db.Add(account);
		}
		account.Provider = provider;
		account.ExternalId = externalId;
		account.DisplayName = Clean(request.DisplayName);
		account.Email = Clean(request.Email);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(PeopleAuditActions.ExternalAccountSaved, nameof(PersonExternalAccount), account.Id.ToString(), new { PersonId = id, request.Provider, externalId }, cancellationToken);
		return new ExternalAccountDto(account.Id, account.Provider.ToString(), account.ExternalId, account.DisplayName, account.Email);
	}

	public async Task DeleteExternalAccountAsync(Guid id, Guid accountId, CancellationToken cancellationToken = default)
	{
		var account = await db.Set<PersonExternalAccount>().FirstOrDefaultAsync(a => a.Id == accountId && a.PersonId == id, cancellationToken) ?? throw NotFound("No se encontró la cuenta.");
		db.Remove(account);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(PeopleAuditActions.ExternalAccountDeleted, nameof(PersonExternalAccount), accountId.ToString(), new { PersonId = id, account.Provider, account.ExternalId }, cancellationToken);
	}

	public async Task<IReadOnlyList<OrgChartNodeDto>> OrgChartAsync(CancellationToken cancellationToken = default)
	{
		var people = (await VisiblePeopleAsync(cancellationToken)).Where(p => p.IsActive);
		var nodes = await people
			.OrderBy(p => p.JobRole.Hierarchy).ThenBy(p => p.LastName).ThenBy(p => p.FirstName)
			.Select(p => new OrgChartNodeDto(p.Id, p.FirstName + " " + p.LastName, p.JobRole.Name, p.JobRole.Color, p.Seniority != null ? p.Seniority.Name : null,
				p.ManagerId, p.AvatarFileId != null, p.IsExternal))
			.ToListAsync(cancellationToken);
		// A manager outside the visible set (or inactive) becomes a root of the visible tree.
		var ids = nodes.Select(n => n.Id).ToHashSet();
		return nodes.Select(n => n.ManagerId is { } m && !ids.Contains(m) ? n with { ManagerId = null } : n).ToList();
	}

	public async Task<AvatarDto> GetAvatarAsync(Guid id, CancellationToken cancellationToken = default)
	{
		await EnsureVisibleAsync(id, cancellationToken);
		return await ReadAvatarAsync(id, cancellationToken);
	}

	public async Task SetAvatarAsync(Guid id, AvatarDto request, CancellationToken cancellationToken = default) =>
		await WriteAvatarAsync(id, request, cancellationToken);

	public async Task DeleteAvatarAsync(Guid id, CancellationToken cancellationToken = default) =>
		await WriteAvatarAsync(id, null, cancellationToken);

	public async Task<ProfileDto> ProfileAsync(CancellationToken cancellationToken = default)
	{
		var me = OwnPersonId();
		var today = Today;
		var person = await db.Set<Person>().AsNoTracking().Include(p => p.JobRole).Include(p => p.Seniority).Include(p => p.Manager)
			.FirstOrDefaultAsync(p => p.Id == me, cancellationToken) ?? throw NotFound();
		var teams = await db.Set<TeamMember>().AsNoTracking().Where(m => m.PersonId == me && m.From <= today && (m.To == null || m.To >= today))
			.Select(m => new PersonTeamDto(m.Id, m.TeamId, m.Team.Name, m.From, m.To, m.Team.LeadPersonId == me))
			.ToListAsync(cancellationToken);
		var assignments = (await AssignmentsOfAsync(me, cancellationToken)).Where(a => a.IsCurrent).ToList();
		return new ProfileDto
		{
			PersonId = person.Id,
			FullName = person.FullName,
			Email = person.Email,
			Phone = person.Phone,
			Location = person.Location,
			JobRoleName = person.JobRole.Name,
			SeniorityName = person.Seniority?.Name,
			ManagerName = person.Manager?.FullName,
			HireDate = person.HireDate,
			HasAvatar = person.AvatarFileId is not null,
			Teams = teams,
			Assignments = assignments,
		};
	}

	public async Task<ProfileDto> UpdateProfileAsync(UpdateProfileRequest request, CancellationToken cancellationToken = default)
	{
		var me = OwnPersonId();
		var person = await db.Set<Person>().FirstOrDefaultAsync(p => p.Id == me, cancellationToken) ?? throw NotFound();
		person.Phone = Clean(request.Phone);
		person.Location = Clean(request.Location);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(PeopleAuditActions.ProfileUpdated, nameof(Person), me.ToString(), request, cancellationToken);
		return await ProfileAsync(cancellationToken);
	}

	public Task<AvatarDto> GetProfileAvatarAsync(CancellationToken cancellationToken = default) => ReadAvatarAsync(OwnPersonId(), cancellationToken);

	public Task SetProfileAvatarAsync(AvatarDto request, CancellationToken cancellationToken = default) => WriteAvatarAsync(OwnPersonId(), request, cancellationToken);

	public Task DeleteProfileAvatarAsync(CancellationToken cancellationToken = default) => WriteAvatarAsync(OwnPersonId(), null, cancellationToken);

	private async Task<AvatarDto> ReadAvatarAsync(Guid personId, CancellationToken cancellationToken)
	{
		var file = await db.Set<Person>().AsNoTracking().Where(p => p.Id == personId && p.AvatarFile != null)
			.Select(p => new { p.AvatarFile!.ContentType, p.AvatarFile.Content, p.AvatarFile.Name })
			.FirstOrDefaultAsync(cancellationToken);
		return file?.Content is { Length: > 0 } content
			? new AvatarDto { ContentType = file.ContentType, Base64 = Convert.ToBase64String(content), FileName = file.Name }
			: new AvatarDto { Base64 = string.Empty };
	}

	/// <summary>Replaces (or removes, with null) the avatar. The previous file is deleted.</summary>
	private async Task WriteAvatarAsync(Guid personId, AvatarDto? request, CancellationToken cancellationToken)
	{
		var person = await db.Set<Person>().FirstOrDefaultAsync(p => p.Id == personId, cancellationToken) ?? throw NotFound();
		StoredFile? file = null;
		if (request is not null)
		{
			var bytes = AvatarRules.Decode(request.ContentType, request.Base64)
				?? throw new ValidationRuleException("La imagen tiene que ser PNG, JPG, WEBP o GIF de hasta 1 MB.", ErrorCodes.People.InvalidAvatar);
			file = new StoredFile
			{
				Name = FileNameOf(request.FileName),
				ContentType = request.ContentType.ToLowerInvariant(),
				Size = bytes.Length,
				Sha256 = Convert.ToHexStringLower(SHA256.HashData(bytes)),
				Content = bytes,
			};
			db.Add(file);
		}
		var previous = person.AvatarFileId;
		person.AvatarFileId = file?.Id;
		await db.SaveChangesAsync(cancellationToken);
		if (previous is { } old)
			await db.Set<StoredFile>().Where(f => f.Id == old).ExecuteDeleteAsync(cancellationToken);
		await audit.LogAsync(PeopleAuditActions.AvatarChanged, nameof(Person), personId.ToString(), new { Removed = file is null }, cancellationToken);
	}

	private Guid OwnPersonId() =>
		currentUser.PersonId ?? throw new NotFoundException("Tu usuario no tiene una persona vinculada.", ErrorCodes.People.NoLinkedPerson);

	/// <summary>People the current user may see in the directory.</summary>
	private async Task<IQueryable<Person>> VisiblePeopleAsync(CancellationToken cancellationToken)
	{
		var people = db.Set<Person>().AsNoTracking();
		if (PeopleAccess.SeesEveryone(currentUser))
			return people;
		return (await visibility.GetScopeAsync(cancellationToken)).Filter(people, p => p.Id);
	}

	private async Task EnsureVisibleAsync(Guid personId, CancellationToken cancellationToken)
	{
		if (PeopleAccess.SeesEveryone(currentUser))
			return;
		if (!await visibility.CanSeeAsync(personId, cancellationToken))
			throw new ForbiddenException("La persona no es de tu equipo.");
	}

	private void EnsureCosts(bool edit)
	{
		if (!(edit ? PeopleAccess.CanEditCosts(currentUser) : PeopleAccess.CanSeeCosts(currentUser)))
			throw new ForbiddenException("No tenés permiso para ver o editar costos.");
	}

	private static NotFoundException NotFound(string message = "No se encontró la persona.") => new(message);

	private static string FileNameOf(string? name)
	{
		var clean = string.IsNullOrWhiteSpace(name) ? "avatar" : Path.GetFileName(name.Trim());
		return clean.Length > 200 ? clean[..200] : clean;
	}

	internal static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
