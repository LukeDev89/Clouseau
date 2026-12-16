using Microsoft.Extensions.DependencyInjection;

namespace Quorum.Services.Clientes;

public static class ClientesServiceCollectionExtensions
{
	/// <summary>
	/// Servicios del módulo Clientes. Ya lo invoca Quorum.Api/Program.cs: el módulo registra acá sus servicios (y workers en la API) sin tocar
	/// archivos compartidos. Los validadores de FluentValidation se registran solos (AddQuorumCore).
	/// </summary>
	public static IServiceCollection AddQuorumClientes(this IServiceCollection services)
	{
		services.AddScoped<IClientService, ClientService>();
		return services;
	}
}
