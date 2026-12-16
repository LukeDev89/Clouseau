using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Quorum.Services.Tableros.Providers;

namespace Quorum.Services.Tableros;

/// <summary>
/// Periodic sync of every active board connection: waits <c>Boards:StartupDelaySeconds</c> after startup and then runs every
/// <c>Boards:SyncIntervalMinutes</c> minutes (15 by default). <c>Boards:WorkerEnabled=false</c> turns it off.
/// </summary>
public sealed class BoardSyncWorker(IServiceScopeFactory scopes, IOptions<BoardsOptions> options, ILogger<BoardSyncWorker> logger) : BackgroundService
{
	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		var settings = options.Value;
		if (!settings.WorkerEnabled)
		{
			logger.LogInformation("Board sync worker disabled (Boards:WorkerEnabled=false)");
			return;
		}
		try
		{
			await Task.Delay(TimeSpan.FromSeconds(Math.Max(0, settings.StartupDelaySeconds)), stoppingToken);
		}
		catch (OperationCanceledException)
		{
			return;
		}
		using var timer = new PeriodicTimer(TimeSpan.FromMinutes(Math.Max(1, settings.SyncIntervalMinutes)));
		do
		{
			try
			{
				await using var scope = scopes.CreateAsyncScope();
				var ok = await scope.ServiceProvider.GetRequiredService<IBoardSyncService>().SyncAllAsync(stoppingToken);
				logger.LogInformation("Board sync pass finished: {Count} connections synced", ok);
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				logger.LogWarning(ex, "Board sync pass failed");
			}
		}
		while (await timer.WaitForNextTickAsync(stoppingToken));
	}
}
