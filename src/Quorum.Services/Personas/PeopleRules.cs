using Quorum.Contracts.Seguridad;

namespace Quorum.Services.Personas;

/// <summary>
/// Who sees what in the People module. The whole directory: Administrator, HR (Personas.Editar) and Finance (Personas.VerCostos). Anyone else
/// with Personas.Ver (for example a project manager) only sees themselves and their people (IVisibilityService).
/// Costs: Personas.VerCostos (read) and Personas.EditarCostos (write), always on a visible person.
/// </summary>
public static class PeopleAccess
{
	public static bool SeesEveryone(ICurrentUser user) =>
		user.IsAdministrator || user.HasPermission(QuorumPermissions.Personas.Editar) || user.HasPermission(QuorumPermissions.Personas.VerCostos);

	public static bool CanEdit(ICurrentUser user) => user.IsAdministrator || user.HasPermission(QuorumPermissions.Personas.Editar);

	public static bool CanSeeCosts(ICurrentUser user) => user.IsAdministrator || user.HasPermission(QuorumPermissions.Personas.VerCostos);

	public static bool CanEditCosts(ICurrentUser user) => user.IsAdministrator || user.HasPermission(QuorumPermissions.Personas.EditarCostos);
}

/// <summary>Pure rules of the reporting line (ManagerId).</summary>
public static class ManagerHierarchy
{
	/// <summary>
	/// True if setting <paramref name="newManagerId"/> as manager of <paramref name="personId"/> closes a loop: walking up from the new manager
	/// reaches the person. <paramref name="managerOf"/> has the current manager of each person (the person's own entry is ignored).
	/// </summary>
	public static bool CreatesCycle(Guid personId, Guid? newManagerId, IReadOnlyDictionary<Guid, Guid?> managerOf)
	{
		if (newManagerId is not { } current)
			return false;
		var visited = new HashSet<Guid>();
		Guid? cursor = current;
		while (cursor is { } id)
		{
			if (id == personId)
				return true;
			if (!visited.Add(id))
				return false; // a previous cycle that does not involve this person
			cursor = managerOf.TryGetValue(id, out var next) ? next : null;
		}
		return false;
	}
}

/// <summary>Validity periods (From/To inclusive, To null = open).</summary>
public static class Periods
{
	public static bool Overlap(DateOnly fromA, DateOnly? toA, DateOnly fromB, DateOnly? toB) =>
		fromA <= (toB ?? DateOnly.MaxValue) && fromB <= (toA ?? DateOnly.MaxValue);

	public static bool IsCurrent(DateOnly from, DateOnly? to, DateOnly today) => from <= today && (to is null || to >= today);
}

/// <summary>Cost validity: each rate is valid until the day before the next one.</summary>
public static class CostRateTimeline
{
	public static IReadOnlyList<(T Rate, DateOnly? ValidTo, bool IsCurrent)> Build<T>(IEnumerable<T> rates, Func<T, DateOnly> validFrom, DateOnly today)
	{
		var ordered = rates.OrderBy(validFrom).ToList();
		var result = new List<(T, DateOnly?, bool)>(ordered.Count);
		for (var i = 0; i < ordered.Count; i++)
		{
			DateOnly? to = i + 1 < ordered.Count ? validFrom(ordered[i + 1]).AddDays(-1) : null;
			var current = validFrom(ordered[i]) <= today && (to is null || to >= today);
			result.Add((ordered[i], to, current));
		}
		result.Reverse();
		return result;
	}
}

/// <summary>Avatar validation: an image (png, jpeg, webp or gif) up to <see cref="MaxBytes"/>.</summary>
public static class AvatarRules
{
	public const int MaxBytes = 1024 * 1024;
	public static readonly IReadOnlySet<string> ContentTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "image/png", "image/jpeg", "image/webp", "image/gif" };

	/// <summary>Decoded bytes, or null if the content type, the base64 or the size are not valid.</summary>
	public static byte[]? Decode(string? contentType, string? base64)
	{
		if (contentType is null || !ContentTypes.Contains(contentType) || string.IsNullOrWhiteSpace(base64))
			return null;
		var raw = base64.Contains(',', StringComparison.Ordinal) ? base64[(base64.IndexOf(',', StringComparison.Ordinal) + 1)..] : base64;
		var buffer = new byte[raw.Length];
		if (!Convert.TryFromBase64String(raw.Trim(), buffer, out var written) || written == 0 || written > MaxBytes)
			return null;
		return buffer[..written];
	}
}
