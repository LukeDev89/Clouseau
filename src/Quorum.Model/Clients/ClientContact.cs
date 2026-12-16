using Quorum.Model.Common;

namespace Quorum.Model.Clients;

/// <summary>Contacto de un client.</summary>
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
