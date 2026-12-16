using Quorum.Model.Comun;
using Quorum.Model.Personas;

namespace Quorum.Model.Proyectos;

/// <summary>Asignación de una persona a un proyecto.</summary>
public class ProjectAssignment : AuditableEntity
{
	public Guid ProjectId { get; set; }
	public Project Project { get; set; } = null!;
	public Guid PersonId { get; set; }
	public Person Person { get; set; } = null!;
	public Guid? JobRoleId { get; set; }
	public JobRole? JobRole { get; set; }
	public DateOnly From { get; set; }
	public DateOnly? To { get; set; }
	public decimal SoldAllocationPercent { get; set; }
	public decimal PlannedAllocationPercent { get; set; }
	public decimal? BillRateOverride { get; set; }
}
