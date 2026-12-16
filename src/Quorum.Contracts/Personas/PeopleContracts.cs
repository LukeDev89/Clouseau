using Quorum.Contracts.Comun;

namespace Quorum.Contracts.Personas;

/// <summary>Providers for external accounts (same names as the model enum).</summary>
public static class ExternalProviders
{
	public const string AzureDevOps = "AzureDevOps";
	public const string Jira = "Jira";
	public const string GitHub = "GitHub";
	public const string GitLab = "GitLab";

	public static IReadOnlyList<string> All { get; } = [AzureDevOps, Jira, GitHub, GitLab];
}

/// <summary>Directory filters.</summary>
public sealed class PersonQuery : PageQuery
{
	public Guid? TeamId { get; set; }
	public Guid? JobRoleId { get; set; }

	/// <summary>null = all, true = active only, false = inactive only.</summary>
	public bool? Active { get; set; } = true;

	/// <summary>null = all, true = external only, false = employees only.</summary>
	public bool? External { get; set; }
}

public sealed record PersonListItemDto(
	Guid Id,
	string FullName,
	string Email,
	string? Phone,
	string JobRoleName,
	string? JobRoleColor,
	string? SeniorityName,
	string? ManagerName,
	bool IsExternal,
	string? ExternalCompany,
	bool IsActive,
	bool HasAvatar,
	IReadOnlyList<string> Teams);

public sealed record LinkedUserDto(Guid UserId, string UserName, bool IsActive, DateTimeOffset? LastLoginAt);

public sealed record PersonTeamDto(Guid MembershipId, Guid TeamId, string TeamName, DateOnly From, DateOnly? To, bool IsLead);

public sealed record ExternalAccountDto(Guid Id, string Provider, string ExternalId, string? DisplayName, string? Email);

/// <summary>Person card: data, teams, external accounts and linked user. The flags tell the web what the current user may do.</summary>
public sealed class PersonDto
{
	public Guid Id { get; set; }
	public string FirstName { get; set; } = string.Empty;
	public string LastName { get; set; } = string.Empty;
	public string FullName { get; set; } = string.Empty;
	public string Email { get; set; } = string.Empty;
	public string? Phone { get; set; }
	public string? DocumentNumber { get; set; }
	public DateOnly? BirthDate { get; set; }
	public DateOnly HireDate { get; set; }
	public DateOnly? TerminationDate { get; set; }
	public bool IsExternal { get; set; }
	public string? ExternalCompany { get; set; }
	public string? Province { get; set; }
	public string? Location { get; set; }
	public Guid JobRoleId { get; set; }
	public string JobRoleName { get; set; } = string.Empty;
	public Guid? SeniorityId { get; set; }
	public string? SeniorityName { get; set; }
	public Guid? ManagerId { get; set; }
	public string? ManagerName { get; set; }
	public decimal? WorkdayHours { get; set; }
	public bool IsActive { get; set; }
	public bool HasAvatar { get; set; }
	public int DirectReports { get; set; }
	public List<PersonTeamDto> Teams { get; set; } = [];
	public List<ExternalAccountDto> ExternalAccounts { get; set; } = [];
	public LinkedUserDto? LinkedUser { get; set; }
	public bool CanEdit { get; set; }
	public bool CanSeeCosts { get; set; }
	public bool CanEditCosts { get; set; }
}

public sealed class SavePersonRequest
{
	public string FirstName { get; set; } = string.Empty;
	public string LastName { get; set; } = string.Empty;
	public string Email { get; set; } = string.Empty;
	public string? Phone { get; set; }
	public string? DocumentNumber { get; set; }
	public DateOnly? BirthDate { get; set; }
	public DateOnly HireDate { get; set; }
	public DateOnly? TerminationDate { get; set; }
	public bool IsExternal { get; set; }
	public string? ExternalCompany { get; set; }
	public string? Province { get; set; }
	public string? Location { get; set; }
	public Guid JobRoleId { get; set; }
	public Guid? SeniorityId { get; set; }
	public Guid? ManagerId { get; set; }
	public decimal? WorkdayHours { get; set; }
	public bool IsActive { get; set; } = true;
}

/// <summary>A project assignment seen from the person card.</summary>
public sealed record PersonAssignmentDto(
	Guid AssignmentId,
	Guid ProjectId,
	string ProjectCode,
	string ProjectName,
	string ProjectStatus,
	string? ClientName,
	string? JobRoleName,
	DateOnly From,
	DateOnly? To,
	decimal SoldAllocationPercent,
	decimal PlannedAllocationPercent,
	bool IsCurrent);

/// <summary>Cost validity: <see cref="ValidTo"/> is the day before the next rate (null = current).</summary>
public sealed record PersonCostRateDto(Guid Id, DateOnly ValidFrom, DateOnly? ValidTo, decimal MonthlyCost, string Currency, decimal MonthlyHours, decimal HourlyCost, bool IsCurrent);

public sealed class SaveCostRateRequest
{
	public DateOnly ValidFrom { get; set; }
	public decimal MonthlyCost { get; set; }
	public string Currency { get; set; } = "ARS";

	/// <summary>0 or empty = workday * 21.</summary>
	public decimal? MonthlyHours { get; set; }
}

public sealed class SaveExternalAccountRequest
{
	public string Provider { get; set; } = ExternalProviders.AzureDevOps;
	public string ExternalId { get; set; } = string.Empty;
	public string? DisplayName { get; set; }
	public string? Email { get; set; }
}

/// <summary>One node of the org chart (flat list; the web builds the tree from <see cref="ManagerId"/>).</summary>
public sealed record OrgChartNodeDto(Guid Id, string FullName, string JobRoleName, string? JobRoleColor, string? SeniorityName, Guid? ManagerId, bool HasAvatar, bool IsExternal);

/// <summary>Avatar as base64 (the web shows it as a data URL).</summary>
public sealed class AvatarDto
{
	public string ContentType { get; set; } = "image/png";
	public string Base64 { get; set; } = string.Empty;
	public string? FileName { get; set; }
}

/// <summary>Own profile (/perfil).</summary>
public sealed class ProfileDto
{
	public Guid PersonId { get; set; }
	public string FullName { get; set; } = string.Empty;
	public string Email { get; set; } = string.Empty;
	public string? Phone { get; set; }
	public string? Location { get; set; }
	public string JobRoleName { get; set; } = string.Empty;
	public string? SeniorityName { get; set; }
	public string? ManagerName { get; set; }
	public DateOnly HireDate { get; set; }
	public bool HasAvatar { get; set; }
	public List<PersonTeamDto> Teams { get; set; } = [];
	public List<PersonAssignmentDto> Assignments { get; set; } = [];
}

public sealed class UpdateProfileRequest
{
	public string? Phone { get; set; }
	public string? Location { get; set; }
}

public sealed record JobRoleDto(Guid Id, string Name, int Hierarchy, string? Color, int PeopleCount);

public sealed class SaveJobRoleRequest
{
	public string Name { get; set; } = string.Empty;
	public int Hierarchy { get; set; }
	public string? Color { get; set; }
}

public sealed record SeniorityDto(Guid Id, string Name, int Order, int PeopleCount);

public sealed class SaveSeniorityRequest
{
	public string Name { get; set; } = string.Empty;
	public int Order { get; set; }
}

public sealed record TeamListItemDto(Guid Id, string Name, string? Description, Guid? LeadPersonId, string? LeadName, bool IsActive, int CurrentMembers);

public sealed record TeamMemberDto(Guid Id, Guid PersonId, string PersonName, string? JobRoleName, DateOnly From, DateOnly? To, bool IsCurrent);

public sealed class TeamDto
{
	public Guid Id { get; set; }
	public string Name { get; set; } = string.Empty;
	public string? Description { get; set; }
	public Guid? LeadPersonId { get; set; }
	public string? LeadName { get; set; }
	public bool IsActive { get; set; }
	public List<TeamMemberDto> Members { get; set; } = [];
}

public sealed class SaveTeamRequest
{
	public string Name { get; set; } = string.Empty;
	public string? Description { get; set; }
	public Guid? LeadPersonId { get; set; }
	public bool IsActive { get; set; } = true;
}

public sealed class SaveTeamMemberRequest
{
	public Guid PersonId { get; set; }
	public DateOnly From { get; set; }
	public DateOnly? To { get; set; }
}
