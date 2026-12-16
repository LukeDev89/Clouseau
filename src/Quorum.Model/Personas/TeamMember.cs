using Quorum.Model.Comun;

namespace Quorum.Model.Personas;

/// <summary>Pertenencia de una persona a un equipo en un período.</summary>
public class TeamMember : AuditableEntity
{
	public Guid TeamId { get; set; }
	public Team Team { get; set; } = null!;
	public Guid PersonId { get; set; }
	public Person Person { get; set; } = null!;
	public DateOnly From { get; set; }
	public DateOnly? To { get; set; }
}
