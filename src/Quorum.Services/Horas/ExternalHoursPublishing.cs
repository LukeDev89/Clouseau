using System.Threading.Channels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Quorum.Services.Horas;

/// <summary>
/// Queue of time entries to publish on external boards (IPublicadorDeHorasExternas, implemented by Tableros). Saving hours only enqueues;
/// <see cref="ExternalHoursPublishWorker"/> publishes in the background so a slow or failing board never blocks the grid.
/// </summary>
public sealed class ExternalHoursPublishQueue
{
	private readonly Channel<Guid> _channel = Channel.CreateUnbounded<Guid>(new UnboundedChannelOptions { SingleReader = true });

	public void Enqueue(Guid timeEntryId) => _channel.Writer.TryWrite(timeEntryId);

	public ChannelReader<Guid> Reader => _channel.Reader;
}

/// <summary>Calls every registered publisher, isolating their failures (logged, never thrown).</summary>
public static class ExternalHoursDispatcher
{
	public static async Task PublishAsync(IEnumerable<IPublicadorDeHorasExternas> publishers, Guid timeEntryId, ILogger logger, CancellationToken cancellationToken)
	{
		foreach (var publisher in publishers)
		{
			try
			{
				await publisher.PublicarAsync(timeEntryId, cancellationToken);
			}
			catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
			{
				logger.LogWarning(ex, "Publisher {Publisher} failed to publish time entry {TimeEntryId}", publisher.GetType().Name, timeEntryId);
			}
		}
	}

	/// <summary>
	/// Removal runs before the entry is deleted (publishers still need its data), bounded by <paramref name="timeout"/> so the user is
	/// never kept waiting by a board.
	/// </summary>
	public static async Task RetireAsync(IEnumerable<IPublicadorDeHorasExternas> publishers, Guid timeEntryId, TimeSpan timeout, ILogger logger)
	{
		using var cts = new CancellationTokenSource(timeout);
		foreach (var publisher in publishers)
		{
			try
			{
				await publisher.RetirarAsync(timeEntryId, cts.Token);
			}
			catch (Exception ex)
			{
				logger.LogWarning(ex, "Publisher {Publisher} failed to retire time entry {TimeEntryId}", publisher.GetType().Name, timeEntryId);
			}
		}
	}
}

/// <summary>Drains <see cref="ExternalHoursPublishQueue"/> with a scope per entry.</summary>
public sealed class ExternalHoursPublishWorker(ExternalHoursPublishQueue queue, IServiceScopeFactory scopes, ILogger<ExternalHoursPublishWorker> logger) : BackgroundService
{
	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		try
		{
			await foreach (var timeEntryId in queue.Reader.ReadAllAsync(stoppingToken))
			{
				await using var scope = scopes.CreateAsyncScope();
				var publishers = scope.ServiceProvider.GetServices<IPublicadorDeHorasExternas>().ToList();
				if (publishers.Count > 0)
					await ExternalHoursDispatcher.PublishAsync(publishers, timeEntryId, logger, stoppingToken);
			}
		}
		catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
		{
			// Shutting down.
		}
	}
}
