using Quorum.Contracts.Common;

namespace Quorum.Services.Common;

public static class PagingExtensions
{
	/// <summary>Account y trae la página requested (la query ya has que venir ordenada).</summary>
	public static async Task<PagedResult<T>> ToPagedResultAsync<T>(this IQueryable<T> query, PageQuery page, CancellationToken cancellationToken = default)
	{
		var total = await query.CountAsync(cancellationToken);
		var items = await query.Skip(page.Skip).Take(page.SafePageSize).ToListAsync(cancellationToken);
		return new PagedResult<T>(items, total, page.SafePage, page.SafePageSize);
	}

	/// <summary>Text de búsqueda normalized para ILike (null si no hay búsqueda).</summary>
	public static string? LikePattern(string? search) =>
		string.IsNullOrWhiteSpace(search) ? null : "%" + search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
}
