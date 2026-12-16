using Microsoft.Extensions.DependencyInjection;

namespace Quorum.Services.Personas;

public static class PersonasServiceCollectionExtensions
{
	/// <summary>
	/// Servicios del módulo Personas. Ya lo invoca Quorum.Api/Program.cs: el módulo registra acá sus servicios (y workers en la API) sin tocar
	/// archivos compartidos. Los validadores de FluentValidation se registran solos (AddQuorumCore).
	/// </summary>
	public static IServiceCollection AddQuorumPersonas(this IServiceCollection services)
	{
		services.AddScoped<IPersonService, PersonService>();
		services.AddScoped<IOrganizationCatalogService, OrganizationCatalogService>();
		return services;
	}
}
