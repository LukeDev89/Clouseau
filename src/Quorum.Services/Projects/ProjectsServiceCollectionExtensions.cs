using Microsoft.Extensions.DependencyInjection;

namespace Quorum.Services.Projects;

public static class ProjectsServiceCollectionExtensions
{
	/// <summary>
	/// Services del módulo Projects. Ya lo invoca Quorum.Api/Program.cs: el módulo registra acá sus services (y workers en la API) sin tocar
	/// archivos compartidos. Los validadores de FluentValidation se registran solos (AddQuorumCore).
	/// </summary>
	public static IServiceCollection AddQuorumProjects(this IServiceCollection services)
	{
		services.AddScoped<IProjectService, ProjectService>();
		services.AddScoped<IOccupancyService, OccupancyService>();
		return services;
	}
}
