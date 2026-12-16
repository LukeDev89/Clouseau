namespace Quorum.Contracts.Comun;

/// <summary>Elemento simple para combos y selectores (id + texto + dato secundario opcional).</summary>
public sealed record LookupItem(Guid Id, string Text, string? Secondary = null);
