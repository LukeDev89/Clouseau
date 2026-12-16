using Quorum.Model.Comun;

namespace Quorum.Model.Sistema;

/// <summary>Configuración clave/valor.</summary>
public class SystemSetting : AuditableEntity
{
	public string Key { get; set; } = string.Empty;
	public string? Value { get; set; }
	public SettingType Type { get; set; }
}
