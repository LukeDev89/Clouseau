using Quorum.Model.Comun;
using Quorum.Model.Personas;

namespace Quorum.Model.Inventario;

/// <summary>Asignación de un puesto de una licencia a una persona.</summary>
public class SoftwareLicenseAssignment : AuditableEntity
{
	public Guid LicenseId { get; set; }
	public SoftwareLicense License { get; set; } = null!;
	public Guid PersonId { get; set; }
	public Person Person { get; set; } = null!;
	public DateOnly From { get; set; }
	public DateOnly? To { get; set; }
}
