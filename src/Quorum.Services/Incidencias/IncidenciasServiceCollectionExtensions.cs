using Microsoft.Extensions.DependencyInjection;

namespace Quorum.Services.Incidencias;

public static class IncidenciasServiceCollectionExtensions
{
	/// <summary>
	/// Servicios del módulo Incidencias. Ya lo invoca Quorum.Api/Program.cs: el módulo registra acá sus servicios (y workers en la API) sin tocar
	/// archivos compartidos. Los validadores de FluentValidation se registran solos (AddQuorumCore).
	/// </summary>
	public static IServiceCollection AddQuorumIncidencias(this IServiceCollection services)
	{
		return services;
	}
}
