using Microsoft.Extensions.DependencyInjection;

namespace Quorum.Services.Incidencias;

public static class IncidenciasServiceCollectionExtensions
{
	/// <summary>HR incidents module services (Program.cs already calls it). FluentValidation validators register themselves.</summary>
	public static IServiceCollection AddQuorumIncidencias(this IServiceCollection services)
	{
		services.AddScoped<IIncidentService, IncidentService>();
		return services;
	}
}
