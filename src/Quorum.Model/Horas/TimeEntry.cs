using Quorum.Model.Comun;
using Quorum.Model.Personas;
using Quorum.Model.Proyectos;
using Quorum.Model.Tableros;

namespace Quorum.Model.Horas;

/// <summary>Imputación de horas.</summary>
public class TimeEntry : AuditableEntity
{
	public Guid TimesheetId { get; set; }
	public Timesheet Timesheet { get; set; } = null!;
	public Guid PersonId { get; set; }
	public Person Person { get; set; } = null!;
	public DateOnly Date { get; set; }
	public Guid ProjectId { get; set; }
	public Project Project { get; set; } = null!;
	public Guid? WorkItemId { get; set; }
	public WorkItem? WorkItem { get; set; }
	public Guid? ActivityTypeId { get; set; }
	public ActivityType? ActivityType { get; set; }
	public decimal Hours { get; set; }
	public string? Comment { get; set; }
	public bool IsBillable { get; set; }
	public DateTimeOffset? ExternalSyncedAt { get; set; }
	public string? ExternalWorklogId { get; set; }
}
