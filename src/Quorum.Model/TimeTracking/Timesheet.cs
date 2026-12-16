using Quorum.Model.Common;
using Quorum.Model.People;
using Quorum.Model.Security;

namespace Quorum.Model.TimeTracking;

/// <summary>Week de hours de una person.</summary>
public class Timesheet : AuditableEntity
{
	public Guid PersonId { get; set; }
	public Person Person { get; set; } = null!;
	/// <summary>Monday de la week.</summary>
	public DateOnly WeekStart { get; set; }
	public TimesheetStatus Status { get; set; }
	public DateTimeOffset? SubmittedAt { get; set; }
	public Guid? DecidedById { get; set; }
	public User? DecidedBy { get; set; }
	public DateTimeOffset? DecidedAt { get; set; }
	public string? RejectionReason { get; set; }
	public List<TimeEntry> Entries { get; set; } = [];
}
