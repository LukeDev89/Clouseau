using Quorum.Model.Common;

namespace Quorum.Model.Settings;

/// <summary>Configuración key/value.</summary>
public class SystemSetting : AuditableEntity
{
	public string Key { get; set; } = string.Empty;
	public string? Value { get; set; }
	public SettingType Type { get; set; }
}
