using Microsoft.Extensions.DependencyInjection;

namespace Quorum.Services.Feedback;

public static class FeedbackServiceCollectionExtensions
{
	/// <summary>
	/// Servicios del módulo Feedback. Ya lo invoca Quorum.Api/Program.cs: el módulo registra acá sus servicios (y workers en la API) sin tocar
	/// archivos compartidos. Los validadores de FluentValidation se registran solos (AddQuorumCore).
	/// </summary>
	public static IServiceCollection AddQuorumFeedback(this IServiceCollection services)
	{
		return services;
	}
}
