namespace Quorum.Contracts.Common;

/// <summary>Simple item for combos and pickers (id + text + optional secondary data).</summary>
public sealed record LookupItem(Guid Id, string Text, string? Secondary = null);
