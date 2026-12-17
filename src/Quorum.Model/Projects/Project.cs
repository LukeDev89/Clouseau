using Quorum.Model.Clients;
using Quorum.Model.Common;
using Quorum.Model.People;

namespace Quorum.Model.Projects;

/// <summary>Project.</summary>
public class Project : AuditableEntity
{
	public string Code { get; set; } = string.Empty;
	public string Name { get; set; } = string.Empty;
	public string? Description { get; set; }
	public Guid? ClientId { get; set; }
	public Client? Client { get; set; }
	public Guid? ContractId { get; set; }
	public Contract? Contract { get; set; }
	/// <summary>Team the project belongs to: its members and lead reach it (null: only its manager and assignees, besides Projects.ViewAll).</summary>
	public Guid? TeamId { get; set; }
	public Team? Team { get; set; }
	public Guid? ManagerPersonId { get; set; }
	public Person? ManagerPerson { get; set; }
	public DateOnly StartDate { get; set; }
	public DateOnly? EndDate { get; set; }
	public ProjectStatus Status { get; set; } = ProjectStatus.Planned;
	public bool IsInternal { get; set; }
	public bool IsBillable { get; set; } = true;
	public decimal? BudgetHours { get; set; }
	public decimal? BudgetAmount { get; set; }
	public string Currency { get; set; } = Currencies.Ars;
	public string? Color { get; set; }
	public List<ProjectAssignment> Assignments { get; set; } = [];
	public List<ProjectBoardLink> BoardLinks { get; set; } = [];
}
