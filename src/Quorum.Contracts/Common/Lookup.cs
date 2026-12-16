namespace Quorum.Contracts.Common;

/// <summary>Elemento simple para combos y selectores (id + text + dato secundario optional).</summary>
public sealed record LookupItem(Guid Id, string Text, string? Secondary = null);
