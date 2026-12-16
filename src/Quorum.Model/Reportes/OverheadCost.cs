using Quorum.Model.Comun;
using Quorum.Model.Proyectos;

namespace Quorum.Model.Reportes;

/// <summary>Costo operativo mensual (general o de un proyecto).</summary>
public class OverheadCost : AuditableEntity
{
	/// <summary>Primer día del mes.</summary>
	public DateOnly Month { get; set; }
	public string Category { get; set; } = string.Empty;
	public string? Description { get; set; }
	public decimal Amount { get; set; }
	public string Currency { get; set; } = Currencies.Ars;
	/// <summary>null = costo general prorrateable.</summary>
	public Guid? ProjectId { get; set; }
	public Project? Project { get; set; }
}
