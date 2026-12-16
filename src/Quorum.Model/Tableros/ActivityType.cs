using Quorum.Model.Comun;

namespace Quorum.Model.Tableros;

/// <summary>Tipo de actividad (Desarrollo, Reunión, Soporte...).</summary>
public class ActivityType : AuditableEntity
{
	public string Name { get; set; } = string.Empty;
	public bool RequiresComment { get; set; }
	public bool IsBillableDefault { get; set; } = true;
	public bool IsActive { get; set; } = true;
	public string? Color { get; set; }
}
