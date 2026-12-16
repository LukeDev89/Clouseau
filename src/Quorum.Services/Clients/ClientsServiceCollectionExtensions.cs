using Microsoft.Extensions.DependencyInjection;

namespace Quorum.Services.Clients;

public static class ClientsServiceCollectionExtensions
{
	/// <summary>
	/// Services del módulo Clients. Ya lo invoca Quorum.Api/Program.cs: el módulo registra acá sus services (y workers en la API) sin tocar
	/// archivos compartidos. Los validadores de FluentValidation se registran solos (AddQuorumCore).
	/// </summary>
	public static IServiceCollection AddQuorumClients(this IServiceCollection services)
	{
		services.AddScoped<IClientService, ClientService>();
		return services;
	}
}
