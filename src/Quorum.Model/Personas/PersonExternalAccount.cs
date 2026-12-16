using Quorum.Model.Comun;

namespace Quorum.Model.Personas;

/// <summary>Cuenta de la persona en un proveedor externo (mapea asignados de los tableros).</summary>
public class PersonExternalAccount : AuditableEntity
{
	public Guid PersonId { get; set; }
	public Person Person { get; set; } = null!;
	public ExternalProvider Provider { get; set; }
	public string ExternalId { get; set; } = string.Empty;
	public string? DisplayName { get; set; }
	public string? Email { get; set; }
}
