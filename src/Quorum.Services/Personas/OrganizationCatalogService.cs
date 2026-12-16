using FluentValidation;
using Quorum.Contracts.Errores;
using Quorum.Contracts.Personas;
using Quorum.Model.Clientes;
using Quorum.Model.Personas;
using Quorum.Model.Proyectos;
using Quorum.Services.Seguridad;

namespace Quorum.Services.Personas;

/// <summary>Job roles, seniorities and teams (with members and validity periods).</summary>
public interface IOrganizationCatalogService
{
	Task<IReadOnlyList<JobRoleDto>> JobRolesAsync(CancellationToken cancellationToken = default);
	Task<JobRoleDto> SaveJobRoleAsync(Guid? id, SaveJobRoleRequest request, CancellationToken cancellationToken = default);
	Task DeleteJobRoleAsync(Guid id, CancellationToken cancellationToken = default);
	Task<IReadOnlyList<SeniorityDto>> SenioritiesAsync(CancellationToken cancellationToken = default);
	Task<SeniorityDto> SaveSeniorityAsync(Guid? id, SaveSeniorityRequest request, CancellationToken cancellationToken = default);
	Task DeleteSeniorityAsync(Guid id, CancellationToken cancellationToken = default);
	Task<IReadOnlyList<TeamListItemDto>> TeamsAsync(bool includeInactive, CancellationToken cancellationToken = default);
	Task<TeamDto> GetTeamAsync(Guid id, CancellationToken cancellationToken = default);
	Task<TeamDto> SaveTeamAsync(Guid? id, SaveTeamRequest request, CancellationToken cancellationToken = default);
	Task DeleteTeamAsync(Guid id, CancellationToken cancellationToken = default);
	Task<TeamMemberDto> SaveMemberAsync(Guid teamId, Guid? memberId, SaveTeamMemberRequest request, CancellationToken cancellationToken = default);
	Task DeleteMemberAsync(Guid teamId, Guid memberId, CancellationToken cancellationToken = default);
}

public sealed class SaveJobRoleRequestValidator : AbstractValidator<SaveJobRoleRequest>
{
	public SaveJobRoleRequestValidator()
	{
		RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
		RuleFor(x => x.Hierarchy).InclusiveBetween(0, 1000);
		RuleFor(x => x.Color).MaximumLength(20).Matches("^#[0-9a-fA-F]{6}$").When(x => !string.IsNullOrWhiteSpace(x.Color))
			.WithMessage("Color inválido (#RRGGBB).");
	}
}

public sealed class SaveSeniorityRequestValidator : AbstractValidator<SaveSeniorityRequest>
{
	public SaveSeniorityRequestValidator()
	{
		RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
		RuleFor(x => x.Order).InclusiveBetween(0, 1000);
	}
}

public sealed class SaveTeamRequestValidator : AbstractValidator<SaveTeamRequest>
{
	public SaveTeamRequestValidator()
	{
		RuleFor(x => x.Name).NotEmpty().MaximumLength(150);
		RuleFor(x => x.Description).MaximumLength(1000);
	}
}

public sealed class SaveTeamMemberRequestValidator : AbstractValidator<SaveTeamMemberRequest>
{
	public SaveTeamMemberRequestValidator()
	{
		RuleFor(x => x.PersonId).NotEmpty();
		RuleFor(x => x.From).NotEqual(default(DateOnly));
		RuleFor(x => x.To).GreaterThanOrEqualTo(x => x.From).When(x => x.To is not null).WithMessage("El hasta no puede ser anterior al desde.");
	}
}

public sealed class OrganizationCatalogService(QuorumDbContext db, IAuditLogger audit, TimeProvider clock) : IOrganizationCatalogService
{
	private DateOnly Today => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

	public async Task<IReadOnlyList<JobRoleDto>> JobRolesAsync(CancellationToken cancellationToken = default) =>
		await db.Set<JobRole>().AsNoTracking().OrderBy(r => r.Hierarchy).ThenBy(r => r.Name)
			.Select(r => new JobRoleDto(r.Id, r.Name, r.Hierarchy, r.Color, db.Set<Person>().Count(p => p.JobRoleId == r.Id && p.IsActive)))
			.ToListAsync(cancellationToken);

	public async Task<JobRoleDto> SaveJobRoleAsync(Guid? id, SaveJobRoleRequest request, CancellationToken cancellationToken = default)
	{
		var name = request.Name.Trim();
		if (await db.Set<JobRole>().AnyAsync(r => r.Id != id && r.Name.ToLower() == name.ToLower(), cancellationToken))
			throw DuplicateName();
		var role = id is { } existing
			? await db.Set<JobRole>().FirstOrDefaultAsync(r => r.Id == existing, cancellationToken) ?? throw new NotFoundException("No se encontró el rol.")
			: db.Add(new JobRole()).Entity;
		role.Name = name;
		role.Hierarchy = request.Hierarchy;
		role.Color = PersonService.Clean(request.Color);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(PeopleAuditActions.CatalogSaved, nameof(JobRole), role.Id.ToString(), request, cancellationToken);
		return (await JobRolesAsync(cancellationToken)).First(r => r.Id == role.Id);
	}

	public async Task DeleteJobRoleAsync(Guid id, CancellationToken cancellationToken = default)
	{
		var role = await db.Set<JobRole>().FirstOrDefaultAsync(r => r.Id == id, cancellationToken) ?? throw new NotFoundException("No se encontró el rol.");
		if (await db.Set<Person>().AnyAsync(p => p.JobRoleId == id, cancellationToken)
			|| await db.Set<ProjectAssignment>().AnyAsync(a => a.JobRoleId == id, cancellationToken)
			|| await db.Set<ContractRate>().AnyAsync(r => r.JobRoleId == id, cancellationToken))
			throw new QuorumException(ErrorCodes.People.JobRoleInUse, "El rol está en uso (personas, asignaciones o tarifas).");
		db.Remove(role);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(PeopleAuditActions.CatalogDeleted, nameof(JobRole), id.ToString(), new { role.Name }, cancellationToken);
	}

	public async Task<IReadOnlyList<SeniorityDto>> SenioritiesAsync(CancellationToken cancellationToken = default) =>
		await db.Set<Seniority>().AsNoTracking().OrderBy(s => s.Order).ThenBy(s => s.Name)
			.Select(s => new SeniorityDto(s.Id, s.Name, s.Order, db.Set<Person>().Count(p => p.SeniorityId == s.Id && p.IsActive)))
			.ToListAsync(cancellationToken);

	public async Task<SeniorityDto> SaveSeniorityAsync(Guid? id, SaveSeniorityRequest request, CancellationToken cancellationToken = default)
	{
		var name = request.Name.Trim();
		if (await db.Set<Seniority>().AnyAsync(s => s.Id != id && s.Name.ToLower() == name.ToLower(), cancellationToken))
			throw DuplicateName();
		var seniority = id is { } existing
			? await db.Set<Seniority>().FirstOrDefaultAsync(s => s.Id == existing, cancellationToken) ?? throw new NotFoundException("No se encontró la seniority.")
			: db.Add(new Seniority()).Entity;
		seniority.Name = name;
		seniority.Order = request.Order;
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(PeopleAuditActions.CatalogSaved, nameof(Seniority), seniority.Id.ToString(), request, cancellationToken);
		return (await SenioritiesAsync(cancellationToken)).First(s => s.Id == seniority.Id);
	}

	public async Task DeleteSeniorityAsync(Guid id, CancellationToken cancellationToken = default)
	{
		var seniority = await db.Set<Seniority>().FirstOrDefaultAsync(s => s.Id == id, cancellationToken) ?? throw new NotFoundException("No se encontró la seniority.");
		if (await db.Set<Person>().AnyAsync(p => p.SeniorityId == id, cancellationToken) || await db.Set<ContractRate>().AnyAsync(r => r.SeniorityId == id, cancellationToken))
			throw new QuorumException(ErrorCodes.People.SeniorityInUse, "La seniority está en uso (personas o tarifas).");
		db.Remove(seniority);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(PeopleAuditActions.CatalogDeleted, nameof(Seniority), id.ToString(), new { seniority.Name }, cancellationToken);
	}

	public async Task<IReadOnlyList<TeamListItemDto>> TeamsAsync(bool includeInactive, CancellationToken cancellationToken = default)
	{
		var today = Today;
		var teams = db.Set<Team>().AsNoTracking();
		if (!includeInactive)
			teams = teams.Where(t => t.IsActive);
		return await teams.OrderBy(t => t.Name)
			.Select(t => new TeamListItemDto(t.Id, t.Name, t.Description, t.LeadPersonId,
				t.LeadPerson != null ? t.LeadPerson.FirstName + " " + t.LeadPerson.LastName : null, t.IsActive,
				t.Members.Count(m => m.From <= today && (m.To == null || m.To >= today))))
			.ToListAsync(cancellationToken);
	}

	public async Task<TeamDto> GetTeamAsync(Guid id, CancellationToken cancellationToken = default)
	{
		var today = Today;
		var team = await db.Set<Team>().AsNoTracking().Include(t => t.LeadPerson).FirstOrDefaultAsync(t => t.Id == id, cancellationToken)
			?? throw new NotFoundException("No se encontró el equipo.");
		var members = await db.Set<TeamMember>().AsNoTracking().Where(m => m.TeamId == id)
			.OrderBy(m => m.Person.LastName).ThenBy(m => m.Person.FirstName).ThenByDescending(m => m.From)
			.Select(m => new { m.Id, m.PersonId, Name = m.Person.FirstName + " " + m.Person.LastName, Role = m.Person.JobRole.Name, m.From, m.To })
			.ToListAsync(cancellationToken);
		return new TeamDto
		{
			Id = team.Id,
			Name = team.Name,
			Description = team.Description,
			LeadPersonId = team.LeadPersonId,
			LeadName = team.LeadPerson?.FullName,
			IsActive = team.IsActive,
			Members = members.Select(m => new TeamMemberDto(m.Id, m.PersonId, m.Name, m.Role, m.From, m.To, Periods.IsCurrent(m.From, m.To, today))).ToList(),
		};
	}

	public async Task<TeamDto> SaveTeamAsync(Guid? id, SaveTeamRequest request, CancellationToken cancellationToken = default)
	{
		var name = request.Name.Trim();
		if (await db.Set<Team>().AnyAsync(t => t.Id != id && t.Name.ToLower() == name.ToLower(), cancellationToken))
			throw DuplicateName();
		if (request.LeadPersonId is { } lead && !await db.Set<Person>().AnyAsync(p => p.Id == lead, cancellationToken))
			throw new ValidationRuleException("El líder no existe.");
		var team = id is { } existing
			? await db.Set<Team>().FirstOrDefaultAsync(t => t.Id == existing, cancellationToken) ?? throw new NotFoundException("No se encontró el equipo.")
			: db.Add(new Team()).Entity;
		team.Name = name;
		team.Description = PersonService.Clean(request.Description);
		team.LeadPersonId = request.LeadPersonId;
		team.IsActive = request.IsActive;
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(PeopleAuditActions.TeamSaved, nameof(Team), team.Id.ToString(), request, cancellationToken);
		return await GetTeamAsync(team.Id, cancellationToken);
	}

	public async Task DeleteTeamAsync(Guid id, CancellationToken cancellationToken = default)
	{
		var team = await db.Set<Team>().FirstOrDefaultAsync(t => t.Id == id, cancellationToken) ?? throw new NotFoundException("No se encontró el equipo.");
		db.Remove(team);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(PeopleAuditActions.TeamDeleted, nameof(Team), id.ToString(), new { team.Name }, cancellationToken);
	}

	public async Task<TeamMemberDto> SaveMemberAsync(Guid teamId, Guid? memberId, SaveTeamMemberRequest request, CancellationToken cancellationToken = default)
	{
		if (!await db.Set<Team>().AnyAsync(t => t.Id == teamId, cancellationToken))
			throw new NotFoundException("No se encontró el equipo.");
		if (!await db.Set<Person>().AnyAsync(p => p.Id == request.PersonId, cancellationToken))
			throw new ValidationRuleException("La persona no existe.");
		var others = await db.Set<TeamMember>().AsNoTracking()
			.Where(m => m.TeamId == teamId && m.PersonId == request.PersonId && m.Id != memberId)
			.Select(m => new { m.From, m.To }).ToListAsync(cancellationToken);
		if (others.Any(o => Periods.Overlap(o.From, o.To, request.From, request.To)))
			throw new QuorumException(ErrorCodes.People.OverlappingMembership, "La persona ya es miembro del equipo en ese período.");

		var member = memberId is { } existing
			? await db.Set<TeamMember>().FirstOrDefaultAsync(m => m.Id == existing && m.TeamId == teamId, cancellationToken) ?? throw new NotFoundException("No se encontró el miembro.")
			: db.Add(new TeamMember { TeamId = teamId }).Entity;
		member.PersonId = request.PersonId;
		member.From = request.From;
		member.To = request.To;
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(PeopleAuditActions.TeamMemberSaved, nameof(TeamMember), member.Id.ToString(), new { teamId, request.PersonId, request.From, request.To }, cancellationToken);
		return (await GetTeamAsync(teamId, cancellationToken)).Members.First(m => m.Id == member.Id);
	}

	public async Task DeleteMemberAsync(Guid teamId, Guid memberId, CancellationToken cancellationToken = default)
	{
		var member = await db.Set<TeamMember>().FirstOrDefaultAsync(m => m.Id == memberId && m.TeamId == teamId, cancellationToken)
			?? throw new NotFoundException("No se encontró el miembro.");
		db.Remove(member);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(PeopleAuditActions.TeamMemberDeleted, nameof(TeamMember), memberId.ToString(), new { teamId, member.PersonId }, cancellationToken);
	}

	private static QuorumException DuplicateName() => new(ErrorCodes.People.DuplicateName, "Ya existe uno con ese nombre.");
}
