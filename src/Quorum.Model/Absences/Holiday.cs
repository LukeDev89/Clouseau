using Quorum.Model.Common;

namespace Quorum.Model.Absences;

/// <summary>Holiday (national or provincial).</summary>
public class Holiday : AuditableEntity
{
	public DateOnly Date { get; set; }
	public string Name { get; set; } = string.Empty;
	/// <summary>null = national holiday.</summary>
	public string? Province { get; set; }
}
