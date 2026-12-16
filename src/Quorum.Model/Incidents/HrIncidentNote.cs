using Quorum.Model.Common;
using Quorum.Model.Security;

namespace Quorum.Model.Incidents;

/// <summary>Note de seguimiento de una incidencia.</summary>
public class HrIncidentNote : AuditableEntity
{
	public Guid IncidentId { get; set; }
	public HrIncident Incident { get; set; } = null!;
	public Guid AuthorUserId { get; set; }
	public User AuthorUser { get; set; } = null!;
	public string Body { get; set; } = string.Empty;
}
