using Quorum.Model.Common;

namespace Quorum.Model.People;

/// <summary>Role o puesto (Desarrollador, QA, PM...).</summary>
public class JobRole : AuditableEntity
{
	public string Name { get; set; } = string.Empty;
	public int Hierarchy { get; set; }
	public string? Color { get; set; }
}
