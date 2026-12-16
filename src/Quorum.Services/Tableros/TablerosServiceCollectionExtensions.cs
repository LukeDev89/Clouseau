using Microsoft.Extensions.DependencyInjection;

namespace Quorum.Services.Tableros;

public static class TablerosServiceCollectionExtensions
{
	/// <summary>
	/// Servicios del módulo Tableros. Ya lo invoca Quorum.Api/Program.cs: el módulo registra acá sus servicios (y workers en la API) sin tocar
	/// archivos compartidos. Los validadores de FluentValidation se registran solos (AddQuorumCore).
	/// </summary>
	public static IServiceCollection AddQuorumTableros(this IServiceCollection services)
	{
		return services;
	}
}
