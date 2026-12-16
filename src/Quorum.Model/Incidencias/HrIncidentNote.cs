using Quorum.Model.Comun;
using Quorum.Model.Seguridad;

namespace Quorum.Model.Incidencias;

/// <summary>Nota de seguimiento de una incidencia.</summary>
public class HrIncidentNote : AuditableEntity
{
	public Guid IncidentId { get; set; }
	public HrIncident Incident { get; set; } = null!;
	public Guid AuthorUserId { get; set; }
	public User AuthorUser { get; set; } = null!;
	public string Body { get; set; } = string.Empty;
}
