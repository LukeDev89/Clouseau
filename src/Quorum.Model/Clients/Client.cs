using Quorum.Model.Common;

namespace Quorum.Model.Clients;

/// <summary>Client.</summary>
public class Client : AuditableEntity
{
	public string Name { get; set; } = string.Empty;
	public string? TaxId { get; set; }
	public string? Industry { get; set; }
	public bool IsActive { get; set; } = true;
	public string? Notes { get; set; }
	public List<ClientContact> Contacts { get; set; } = [];
	public List<Contract> Contracts { get; set; } = [];
}
