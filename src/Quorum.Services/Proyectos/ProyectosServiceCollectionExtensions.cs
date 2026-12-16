using Microsoft.Extensions.DependencyInjection;

namespace Quorum.Services.Proyectos;

public static class ProyectosServiceCollectionExtensions
{
	/// <summary>
	/// Servicios del módulo Proyectos. Ya lo invoca Quorum.Api/Program.cs: el módulo registra acá sus servicios (y workers en la API) sin tocar
	/// archivos compartidos. Los validadores de FluentValidation se registran solos (AddQuorumCore).
	/// </summary>
	public static IServiceCollection AddQuorumProyectos(this IServiceCollection services)
	{
		services.AddScoped<IProjectService, ProjectService>();
		services.AddScoped<IOccupancyService, OccupancyService>();
		return services;
	}
}
