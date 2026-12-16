using Quorum.Contracts.Common;

namespace Quorum.Web.Components;

public static class QueryExtensions
{
	/// <summary>Copies the table's page, size, search and order to a query with its own filters: <c>new UserQuery { Active = true }.With(q)</c>.</summary>
	public static T With<T>(this T target, PageQuery source) where T : PageQuery
	{
		target.Page = source.Page;
		target.PageSize = source.PageSize;
		target.Search = source.Search;
		target.Sort = source.Sort;
		target.Desc = source.Desc;
		return target;
	}
}
