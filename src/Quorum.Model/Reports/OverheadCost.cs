using Quorum.Model.Common;
using Quorum.Model.Projects;

namespace Quorum.Model.Reports;

/// <summary>Cost operativo monthly (general o de un project).</summary>
public class OverheadCost : AuditableEntity
{
	/// <summary>First día del month.</summary>
	public DateOnly Month { get; set; }
	public string Category { get; set; } = string.Empty;
	public string? Description { get; set; }
	public decimal Amount { get; set; }
	public string Currency { get; set; } = Currencies.Ars;
	/// <summary>null = cost general prorrateable.</summary>
	public Guid? ProjectId { get; set; }
	public Project? Project { get; set; }
}
