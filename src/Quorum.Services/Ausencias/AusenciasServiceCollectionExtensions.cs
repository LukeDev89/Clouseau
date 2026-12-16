using Microsoft.Extensions.DependencyInjection;

namespace Quorum.Services.Ausencias;

public static class AusenciasServiceCollectionExtensions
{
	/// <summary>
	/// Servicios del módulo Ausencias. Ya lo invoca Quorum.Api/Program.cs: el módulo registra acá sus servicios (y workers en la API) sin tocar
	/// archivos compartidos. Los validadores de FluentValidation se registran solos (AddQuorumCore).
	/// </summary>
	public static IServiceCollection AddQuorumAusencias(this IServiceCollection services)
	{
		return services;
	}
}
