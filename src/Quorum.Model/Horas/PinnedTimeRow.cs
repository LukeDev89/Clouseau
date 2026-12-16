using Quorum.Model.Comun;
using Quorum.Model.Personas;
using Quorum.Model.Proyectos;
using Quorum.Model.Tableros;

namespace Quorum.Model.Horas;

/// <summary>Row a person pinned: it shows up in every week of the grid.</summary>
public class PinnedTimeRow : AuditableEntity
{
	public Guid PersonId { get; set; }
	public Person Person { get; set; } = null!;
	public Guid ProjectId { get; set; }
	public Project Project { get; set; } = null!;
	public Guid? WorkItemId { get; set; }
	public WorkItem? WorkItem { get; set; }
	public Guid? ActivityTypeId { get; set; }
	public ActivityType? ActivityType { get; set; }
}
