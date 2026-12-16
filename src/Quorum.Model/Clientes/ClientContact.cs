using Quorum.Model.Comun;

namespace Quorum.Model.Clientes;

/// <summary>Contacto de un cliente.</summary>
public class ClientContact : AuditableEntity
{
	public Guid ClientId { get; set; }
	public Client Client { get; set; } = null!;
	public string Name { get; set; } = string.Empty;
	public string? Email { get; set; }
	public string? Phone { get; set; }
	public string? Role { get; set; }
	public bool ReceivesServiceReport { get; set; }
}
