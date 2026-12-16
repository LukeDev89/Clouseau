using Quorum.Model.Comun;
using Quorum.Model.Personas;
using Quorum.Model.Seguridad;

namespace Quorum.Model.Horas;

/// <summary>Semana de horas de una persona.</summary>
public class Timesheet : AuditableEntity
{
	public Guid PersonId { get; set; }
	public Person Person { get; set; } = null!;
	/// <summary>Lunes de la semana.</summary>
	public DateOnly WeekStart { get; set; }
	public TimesheetStatus Status { get; set; }
	public DateTimeOffset? SubmittedAt { get; set; }
	public Guid? DecidedById { get; set; }
	public User? DecidedBy { get; set; }
	public DateTimeOffset? DecidedAt { get; set; }
	public string? RejectionReason { get; set; }
	public List<TimeEntry> Entries { get; set; } = [];
}
