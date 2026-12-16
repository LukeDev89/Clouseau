using Quorum.Model.Common;

namespace Quorum.Model.Absences;

/// <summary>Holiday (national o de una province).</summary>
public class Holiday : AuditableEntity
{
	public DateOnly Date { get; set; }
	public string Name { get; set; } = string.Empty;
	/// <summary>null = holiday national.</summary>
	public string? Province { get; set; }
}
