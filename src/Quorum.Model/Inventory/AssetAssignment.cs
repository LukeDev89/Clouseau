using Quorum.Model.Common;
using Quorum.Model.People;

namespace Quorum.Model.Inventory;

/// <summary>Asignación de un team a una person.</summary>
public class AssetAssignment : AuditableEntity
{
	public Guid AssetId { get; set; }
	public Asset Asset { get; set; } = null!;
	public Guid PersonId { get; set; }
	public Person Person { get; set; } = null!;
	public DateOnly From { get; set; }
	public DateOnly? To { get; set; }
	public string? Notes { get; set; }
}
