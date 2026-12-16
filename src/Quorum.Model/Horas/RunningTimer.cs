using Quorum.Model.Comun;
using Quorum.Model.Personas;
using Quorum.Model.Proyectos;
using Quorum.Model.Tableros;

namespace Quorum.Model.Horas;

/// <summary>Temporizador en curso (uno por persona).</summary>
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
