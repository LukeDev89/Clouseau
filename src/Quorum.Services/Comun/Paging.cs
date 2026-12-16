using Quorum.Contracts.Comun;

namespace Quorum.Services.Comun;

public static class PagingExtensions
{
	/// <summary>Cuenta y trae la página pedida (la consulta ya tiene que venir ordenada).</summary>
	public static async Task<PagedResult<T>> ToPagedResultAsync<T>(this IQueryable<T> query, PageQuery page, CancellationToken cancellationToken = default)
	{
		var total = await query.CountAsync(cancellationToken);
		var items = await query.Skip(page.Skip).Take(page.SafePageSize).ToListAsync(cancellationToken);
		return new PagedResult<T>(items, total, page.SafePage, page.SafePageSize);
	}

	/// <summary>Texto de búsqueda normalizado para ILike (null si no hay búsqueda).</summary>
	public static string? LikePattern(string? search) =>
		string.IsNullOrWhiteSpace(search) ? null : "%" + search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
}
