using Quorum.Model.Comun;

namespace Quorum.Model.Personas;

/// <summary>Rol o puesto (Desarrollador, QA, PM...).</summary>
public class JobRole : AuditableEntity
{
	public string Name { get; set; } = string.Empty;
	public int Hierarchy { get; set; }
	public string? Color { get; set; }
}
