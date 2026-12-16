using Quorum.Model.Common;

namespace Quorum.Model.Inventory;

/// <summary>Inventory equipment item.</summary>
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
	/// <summary>Useful life for straight-line depreciation (months).</summary>
	public int UsefulLifeMonths { get; set; } = 36;
	public AssetStatus Status { get; set; }
	public string? Notes { get; set; }
	public List<AssetAssignment> Assignments { get; set; } = [];
	public List<AssetEvent> Events { get; set; } = [];
}
