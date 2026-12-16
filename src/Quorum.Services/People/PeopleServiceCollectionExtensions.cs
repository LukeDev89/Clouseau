using Microsoft.Extensions.DependencyInjection;

namespace Quorum.Services.People;

public static class PeopleServiceCollectionExtensions
{
	/// <summary>
	/// Services del módulo People. Ya lo invoca Quorum.Api/Program.cs: el módulo registra acá sus services (y workers en la API) sin tocar
	/// archivos compartidos. Los validadores de FluentValidation se registran solos (AddQuorumCore).
	/// </summary>
	public static IServiceCollection AddQuorumPeople(this IServiceCollection services)
	{
		services.AddScoped<IPersonService, PersonService>();
		services.AddScoped<IOrganizationCatalogService, OrganizationCatalogService>();
		return services;
	}
}
