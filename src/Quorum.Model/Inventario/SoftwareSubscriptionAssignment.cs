using Quorum.Model.Comun;
using Quorum.Model.Personas;

namespace Quorum.Model.Inventario;

/// <summary>Seat of a software subscription assigned to a person.</summary>
public class SoftwareSubscriptionAssignment : AuditableEntity
{
	public Guid SubscriptionId { get; set; }
	public SoftwareSubscription Subscription { get; set; } = null!;
	public Guid PersonId { get; set; }
	public Person Person { get; set; } = null!;
	public DateOnly From { get; set; }
	public DateOnly? To { get; set; }
}
