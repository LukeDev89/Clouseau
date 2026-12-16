using Quorum.Model.Comun;

namespace Quorum.Model.Ausencias;

/// <summary>Feriado (nacional o de una provincia).</summary>
public class Holiday : AuditableEntity
{
	public DateOnly Date { get; set; }
	public string Name { get; set; } = string.Empty;
	/// <summary>null = feriado nacional.</summary>
	public string? Province { get; set; }
}
