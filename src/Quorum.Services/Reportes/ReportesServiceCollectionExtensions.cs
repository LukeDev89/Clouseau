using Microsoft.Extensions.DependencyInjection;

namespace Quorum.Services.Reportes;

public static class ReportesServiceCollectionExtensions
{
	/// <summary>
	/// Servicios del módulo Reportes. Ya lo invoca Quorum.Api/Program.cs: el módulo registra acá sus servicios (y workers en la API) sin tocar
	/// archivos compartidos. Los validadores de FluentValidation se registran solos (AddQuorumCore).
	/// </summary>
	public static IServiceCollection AddQuorumReportes(this IServiceCollection services)
	{
		return services;
	}
}
