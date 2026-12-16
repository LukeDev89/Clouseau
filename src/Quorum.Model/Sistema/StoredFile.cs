using Quorum.Model.Comun;

namespace Quorum.Model.Sistema;

/// <summary>Archivo guardado (en la base o en disco).</summary>
public class StoredFile : AuditableEntity
{
	public string Name { get; set; } = string.Empty;
	public string ContentType { get; set; } = string.Empty;
	public long Size { get; set; }
	public string Sha256 { get; set; } = string.Empty;
	public byte[]? Content { get; set; }
	public string? Path { get; set; }
}
