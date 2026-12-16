using Quorum.Model.Comun;
using Quorum.Model.Personas;
using Quorum.Model.Seguridad;

namespace Quorum.Model.Incidencias;

/// <summary>Incidencia reportada a RRHH.</summary>
public class HrIncident : AuditableEntity
{
	public Guid SubjectPersonId { get; set; }
	public Person SubjectPerson { get; set; } = null!;
	public Guid ReporterUserId { get; set; }
	public User ReporterUser { get; set; } = null!;
	public string Title { get; set; } = string.Empty;
	public string Description { get; set; } = string.Empty;
	public string Category { get; set; } = string.Empty;
	/// <summary>Day the reported event happened.</summary>
	public DateOnly OccurredOn { get; set; }
	public IncidentSeverity Severity { get; set; }
	public IncidentStatus Status { get; set; }
	public DateTimeOffset? ResolvedAt { get; set; }
	public bool IsConfidential { get; set; }
	public List<HrIncidentNote> Notes { get; set; } = [];
}
