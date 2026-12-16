using Quorum.Model.Common;
using Quorum.Model.Settings;

namespace Quorum.Model.People;

/// <summary>Person de la company (empleado o externo).</summary>
public class Person : AuditableEntity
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
	/// <summary>Province (para holidays provincialHolidays).</summary>
	public string? Province { get; set; }
	public string? Location { get; set; }
	public Guid JobRoleId { get; set; }
	public JobRole JobRole { get; set; } = null!;
	public Guid? SeniorityId { get; set; }
	public Seniority? Seniority { get; set; }
	/// <summary>A quién reporta.</summary>
	public Guid? ManagerId { get; set; }
	public Person? Manager { get; set; }
	public Guid? AvatarFileId { get; set; }
	public StoredFile? AvatarFile { get; set; }
	/// <summary>Workday propia (null = la de la company).</summary>
	public decimal? WorkdayHours { get; set; }
	public bool IsActive { get; set; } = true;
	public List<Person> DirectReports { get; set; } = [];
	public List<PersonCostRate> CostRates { get; set; } = [];
	public List<PersonExternalAccount> ExternalAccounts { get; set; } = [];
	public string FullName => $"{FirstName} {LastName}".Trim();
}
