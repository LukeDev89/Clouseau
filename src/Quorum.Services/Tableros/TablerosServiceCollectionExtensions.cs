using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Quorum.Services.Tableros.Providers;

namespace Quorum.Services.Tableros;

public static class TablerosServiceCollectionExtensions
{
	/// <summary>
	/// Boards module: providers (Azure DevOps and Jira through named HTTP clients with retries), token encryption, connections, links, sync
	/// (service and periodic worker), activity types, internal tasks, "My tasks" and the external hours publisher used by Horas.
	/// Settings: section <c>Boards</c> (<see cref="BoardsOptions"/>).
	/// </summary>
	public static IServiceCollection AddQuorumTableros(this IServiceCollection services)
	{
		services.AddOptions<BoardsOptions>().BindConfiguration(BoardsOptions.SectionName);

		services.AddTransient<BoardRetryHandler>();
		foreach (var name in new[] { BoardHttpClients.AzureDevOps, BoardHttpClients.Jira })
		{
			services.AddHttpClient(name)
				.ConfigureHttpClient((sp, c) =>
				{
					c.Timeout = TimeSpan.FromSeconds(Math.Max(5, sp.GetRequiredService<IOptions<BoardsOptions>>().Value.HttpTimeoutSeconds));
					c.DefaultRequestHeaders.UserAgent.ParseAdd("Quorum/1.0");
				})
				.AddHttpMessageHandler<BoardRetryHandler>();
		}
		services.AddSingleton<IBoardProvider, AzureDevOpsBoardProvider>();
		services.AddSingleton<IBoardProvider, JiraBoardProvider>();
		services.AddSingleton<IBoardTokenProtector, BoardTokenProtector>();
		services.AddSingleton<BoardSyncLock>();
		services.AddScoped<IBoardProviderResolver, BoardProviderResolver>();

		services.AddScoped<IBoardConnectionService, BoardConnectionService>();
		services.AddScoped<IProjectBoardLinkService, ProjectBoardLinkService>();
		services.AddScoped<IBoardSyncService, BoardSyncService>();
		services.AddScoped<IActivityTypeService, ActivityTypeService>();
		services.AddScoped<IInternalTaskService, InternalTaskService>();
		services.AddScoped<IMyTasksService, MyTasksService>();
		services.AddScoped<IPublicadorDeHorasExternas, ExternalHoursPublisher>();

		services.AddHostedService<BoardSyncWorker>();
		return services;
	}
}
