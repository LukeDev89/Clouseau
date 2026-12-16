using Microsoft.Extensions.DependencyInjection;

namespace Quorum.Services.Projects;

public static class ProjectsServiceCollectionExtensions
{
	/// <summary>
	/// Services of the Projects module. Already called by Quorum.Api/Program.cs: the module registers its services here (and workers in the API)
	/// without touching shared files. FluentValidation validators register themselves (AddQuorumCore).
	/// </summary>
	public static IServiceCollection AddQuorumProjects(this IServiceCollection services)
	{
		services.AddScoped<IProjectService, ProjectService>();
		services.AddScoped<IOccupancyService, OccupancyService>();
		return services;
	}
}
