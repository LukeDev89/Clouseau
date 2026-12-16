namespace Quorum.Model.Inventario;

/// <summary>Kind of asset timeline entry.</summary>
public enum AssetEventKind
{
	Created,
	Updated,
	Assigned,
	Returned,
	StatusChanged,
	Note,
}
