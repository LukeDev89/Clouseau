using Microsoft.Extensions.DependencyInjection;

namespace Quorum.Services.Incidents;

public static class IncidentsServiceCollectionExtensions
{
	/// <summary>HR incidents module services (Program.cs already calls it). FluentValidation validators register themselves.</summary>
	public static IServiceCollection AddQuorumIncidents(this IServiceCollection services)
	{
		services.AddScoped<IIncidentService, IncidentService>();
		return services;
	}
}
