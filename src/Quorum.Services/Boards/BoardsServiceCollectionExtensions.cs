using Microsoft.Extensions.DependencyInjection;
using Quorum.Services.Boards.Providers;

namespace Quorum.Services.Boards;

public static class BoardsServiceCollectionExtensions
{
	/// <summary>
	/// Boards module: providers (Azure DevOps and Jira through named HTTP clients with retries), token encryption, connections, links, sync
	/// (service and periodic worker), activity types, internal tasks, "My tasks" and the external hours publisher used by TimeTracking.
	/// Settings: section <c>Boards</c> (<see cref="BoardsOptions"/>).
	/// </summary>
	public static IServiceCollection AddQuorumBoards(this IServiceCollection services)
	{
		services.AddOptions<BoardsOptions>().BindConfiguration(BoardsOptions.SectionName);

		foreach (var name in new[] { BoardHttpClients.AzureDevOps, BoardHttpClients.Jira })
		{
			services.AddHttpClient(name)
				.ConfigureHttpClient(c => c.DefaultRequestHeaders.UserAgent.ParseAdd("Quorum/1.0"))
				.AddBoardResilience();
		}
		services.AddSingleton<IBoardProvider, AzureDevOpsBoardProvider>();
		services.AddSingleton<IBoardProvider, JiraBoardProvider>();
		services.AddSingleton<IBoardTokenProtector, BoardTokenProtector>();
		services.AddSingleton<BoardSyncLock>();
		services.AddScoped<IBoardProviderResolver, BoardProviderResolver>();

		services.AddScoped<IBoardAccess, BoardAccess>();
		services.AddScoped<IBoardConnectionService, BoardConnectionService>();
		services.AddScoped<IProjectBoardLinkService, ProjectBoardLinkService>();
		services.AddScoped<IBoardSyncService, BoardSyncService>();
		services.AddScoped<IActivityTypeService, ActivityTypeService>();
		services.AddScoped<IInternalTaskService, InternalTaskService>();
		services.AddScoped<IMyTasksService, MyTasksService>();
		services.AddScoped<IExternalHoursPublisher, ExternalHoursPublisher>();

		services.AddHostedService<BoardSyncWorker>();
		return services;
	}
}
