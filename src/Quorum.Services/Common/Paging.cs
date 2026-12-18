using Quorum.Contracts.Common;

namespace Quorum.Services.Common;

public static class PagingExtensions
{
	/// <summary>Counts and fetches the requested page (the query must already be ordered).</summary>
	public static async Task<PagedResult<T>> ToPagedResultAsync<T>(this IQueryable<T> query, PageQuery page, CancellationToken cancellationToken = default)
	{
		var total = await query.CountAsync(cancellationToken);
		var items = await query.Skip(page.Skip).Take(page.SafePageSize).ToListAsync(cancellationToken);
		return new PagedResult<T>(items, total, page.SafePage, page.SafePageSize);
	}

	/// <summary>Search text normalized for ILike (null if there is no search).</summary>
	public static string? LikePattern(string? search) =>
		string.IsNullOrWhiteSpace(search) ? null : "%" + search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
}
