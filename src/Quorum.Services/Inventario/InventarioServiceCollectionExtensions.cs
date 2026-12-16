using Microsoft.Extensions.DependencyInjection;

namespace Quorum.Services.Inventario;

public static class InventarioServiceCollectionExtensions
{
	/// <summary>
	/// Servicios del módulo Inventario. Ya lo invoca Quorum.Api/Program.cs: el módulo registra acá sus servicios (y workers en la API) sin tocar
	/// archivos compartidos. Los validadores de FluentValidation se registran solos (AddQuorumCore).
	/// </summary>
	public static IServiceCollection AddQuorumInventario(this IServiceCollection services)
	{
		return services;
	}
}
