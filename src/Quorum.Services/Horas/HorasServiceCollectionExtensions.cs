using Microsoft.Extensions.DependencyInjection;

namespace Quorum.Services.Horas;

public static class HorasServiceCollectionExtensions
{
	/// <summary>
	/// Servicios del módulo Horas. Ya lo invoca Quorum.Api/Program.cs: el módulo registra acá sus servicios (y workers en la API) sin tocar
	/// archivos compartidos. Los validadores de FluentValidation se registran solos (AddQuorumCore).
	/// </summary>
	public static IServiceCollection AddQuorumHoras(this IServiceCollection services)
	{
		return services;
	}
}
