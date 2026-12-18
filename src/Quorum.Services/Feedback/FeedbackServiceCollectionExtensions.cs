using Microsoft.Extensions.DependencyInjection;

namespace Quorum.Services.Feedback;

public static class FeedbackServiceCollectionExtensions
{
	/// <summary>Feedback module services (Program.cs already calls it). FluentValidation validators register themselves (AddQuorumCore).</summary>
	public static IServiceCollection AddQuorumFeedback(this IServiceCollection services)
	{
		services.AddScoped<IFeedbackCatalogService, FeedbackCatalogService>();
		services.AddScoped<IFeedbackCycleService, FeedbackCycleService>();
		services.AddScoped<IFeedbackReviewService, FeedbackReviewService>();
		return services;
	}
}
