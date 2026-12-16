using Quorum.Model.Clientes;
using Quorum.Model.Comun;
using Quorum.Model.Personas;

namespace Quorum.Model.Proyectos;

/// <summary>Proyecto.</summary>
public class Project : AuditableEntity
{
	public string Code { get; set; } = string.Empty;
	public string Name { get; set; } = string.Empty;
	public string? Description { get; set; }
	public Guid? ClientId { get; set; }
	public Client? Client { get; set; }
	public Guid? ContractId { get; set; }
	public Contract? Contract { get; set; }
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
