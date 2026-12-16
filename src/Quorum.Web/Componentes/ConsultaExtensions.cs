using Quorum.Contracts.Comun;

namespace Quorum.Web.Componentes;

public static class ConsultaExtensions
{
	/// <summary>Copia página, tamaño, búsqueda y orden de la tabla a una consulta con filtros propios: <c>new UserQuery { Active = true }.Con(q)</c>.</summary>
	public static T Con<T>(this T target, PageQuery source) where T : PageQuery
	{
		target.Page = source.Page;
		target.PageSize = source.PageSize;
		target.Search = source.Search;
		target.Sort = source.Sort;
		target.Desc = source.Desc;
		return target;
	}
}
