namespace Quorum.Contracts.Comun;

/// <summary>Página de resultados.</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize)
{
	public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(Total / (double)PageSize);

	public static PagedResult<T> Empty(int page = 1, int pageSize = PageQuery.DefaultPageSize) => new([], 0, page, pageSize);
}

/// <summary>
/// Parámetros comunes de un listado paginado (van por query string: ?page=1&amp;pageSize=20&amp;search=...&amp;sort=Name&amp;desc=false).
/// </summary>
public class PageQuery
{
	public const int DefaultPageSize = 20;
	public const int MaxPageSize = 200;

	public int Page { get; set; } = 1;
	public int PageSize { get; set; } = DefaultPageSize;
	public string? Search { get; set; }
	public string? Sort { get; set; }
	public bool Desc { get; set; }

	public int SafePage => Page < 1 ? 1 : Page;
	public int SafePageSize => PageSize < 1 ? DefaultPageSize : Math.Min(PageSize, MaxPageSize);
	public int Skip => (SafePage - 1) * SafePageSize;
}
