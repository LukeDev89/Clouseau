using Microsoft.Extensions.DependencyInjection;

namespace Quorum.Services.People;

public static class PeopleServiceCollectionExtensions
{
	/// <summary>
	/// Services of the People module. Already called by Quorum.Api/Program.cs: the module registers its services here (and workers in the API)
	/// without touching shared files. FluentValidation validators register themselves (AddQuorumCore).
	/// </summary>
	public static IServiceCollection AddQuorumPeople(this IServiceCollection services)
	{
		services.AddScoped<IPersonService, PersonService>();
		services.AddScoped<IOrganizationCatalogService, OrganizationCatalogService>();
		return services;
	}
}
