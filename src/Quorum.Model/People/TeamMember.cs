using Quorum.Model.Common;

namespace Quorum.Model.People;

/// <summary>Pertenencia de una person a un team en un período.</summary>
public class TeamMember : AuditableEntity
{
	public Guid TeamId { get; set; }
	public Team Team { get; set; } = null!;
	public Guid PersonId { get; set; }
	public Person Person { get; set; } = null!;
	public DateOnly From { get; set; }
	public DateOnly? To { get; set; }
}
