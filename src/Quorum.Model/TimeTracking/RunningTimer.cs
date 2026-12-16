using Quorum.Model.Common;
using Quorum.Model.People;
using Quorum.Model.Projects;
using Quorum.Model.Boards;

namespace Quorum.Model.TimeTracking;

/// <summary>Timer en curso (uno por person).</summary>
public class RunningTimer : AuditableEntity
{
	public Guid PersonId { get; set; }
	public Person Person { get; set; } = null!;
	public Guid ProjectId { get; set; }
	public Project Project { get; set; } = null!;
	public Guid? WorkItemId { get; set; }
	public WorkItem? WorkItem { get; set; }
	public Guid? ActivityTypeId { get; set; }
	public ActivityType? ActivityType { get; set; }
	/// <summary>Start of the current running segment (when paused, start of the last one).</summary>
	public DateTimeOffset StartedAt { get; set; }
	/// <summary>Seconds accumulated by previous segments (pause/resume).</summary>
	public long AccumulatedSeconds { get; set; }
	/// <summary>When it was paused (null = running).</summary>
	public DateTimeOffset? PausedAt { get; set; }
	public string? Comment { get; set; }
}
