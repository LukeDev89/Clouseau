using Quorum.Model.Common;
using Quorum.Model.Projects;
using Quorum.Model.Boards;

namespace Quorum.Model.TimeTracking;

/// <summary>
/// Row explicitly added to a week of the grid (project + work item or activity) even before it has hours: rows added from "My tasks",
/// copied from the previous week or created by hand. Rows with hours are derived from the entries.
/// </summary>
public class TimesheetRow : AuditableEntity
{
	public Guid TimesheetId { get; set; }
	public Timesheet Timesheet { get; set; } = null!;
	public Guid ProjectId { get; set; }
	public Project Project { get; set; } = null!;
	public Guid? WorkItemId { get; set; }
	public WorkItem? WorkItem { get; set; }
	public Guid? ActivityTypeId { get; set; }
	public ActivityType? ActivityType { get; set; }
	public int Order { get; set; }
}
