using Quorum.Model.Common;
using Quorum.Model.People;
using Quorum.Model.Projects;
using Quorum.Model.Boards;

namespace Quorum.Model.TimeTracking;

/// <summary>Imputación de hours.</summary>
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
