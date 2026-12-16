using Quorum.Model.Comun;
using Quorum.Model.Personas;

namespace Quorum.Model.Inventario;

/// <summary>Asignación de un equipo a una persona.</summary>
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
