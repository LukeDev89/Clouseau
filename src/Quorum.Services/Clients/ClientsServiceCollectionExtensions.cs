using Microsoft.Extensions.DependencyInjection;

namespace Quorum.Services.Clients;

public static class ClientsServiceCollectionExtensions
{
	/// <summary>
	/// Services of the Clients module. Already called by Quorum.Api/Program.cs: the module registers its services here (and workers in the API)
	/// without touching shared files. FluentValidation validators register themselves (AddQuorumCore).
	/// </summary>
	public static IServiceCollection AddQuorumClients(this IServiceCollection services)
	{
		services.AddScoped<IClientService, ClientService>();
		return services;
	}
}
