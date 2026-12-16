using Microsoft.Extensions.DependencyInjection;

namespace Quorum.Services.Comunicacion;

public static class ComunicacionServiceCollectionExtensions
{
	/// <summary>
	/// Servicios del módulo Comunicacion. Ya lo invoca Quorum.Api/Program.cs: el módulo registra acá sus servicios (y workers en la API) sin tocar
	/// archivos compartidos. Los validadores de FluentValidation se registran solos (AddQuorumCore).
	/// </summary>
	public static IServiceCollection AddQuorumComunicacion(this IServiceCollection services)
	{
		return services;
	}
}
