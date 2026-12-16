using Quorum.Model.Common;
using Quorum.Model.Projects;

namespace Quorum.Model.Reports;

/// <summary>Monthly operating cost (general or for a project).</summary>
public class OverheadCost : AuditableEntity
{
	/// <summary>First day of the month.</summary>
	public DateOnly Month { get; set; }
	public string Category { get; set; } = string.Empty;
	public string? Description { get; set; }
	public decimal Amount { get; set; }
	public string Currency { get; set; } = Currencies.Ars;
	/// <summary>null = general cost to be prorated.</summary>
	public Guid? ProjectId { get; set; }
	public Project? Project { get; set; }
}
