using Quorum.Model.Comun;

namespace Quorum.Model.Inventario;

/// <summary>Equipo del inventario.</summary>
public class Asset : AuditableEntity
{
	public string Code { get; set; } = string.Empty;
	public AssetType Type { get; set; }
	public string? Brand { get; set; }
	public string? Model { get; set; }
	public string? SerialNumber { get; set; }
	public string? Specs { get; set; }
	public DateOnly? PurchaseDate { get; set; }
	public decimal? PurchaseCost { get; set; }
	public string Currency { get; set; } = Currencies.Ars;
	public AssetStatus Status { get; set; }
	public string? Notes { get; set; }
	public List<AssetAssignment> Assignments { get; set; } = [];
}
