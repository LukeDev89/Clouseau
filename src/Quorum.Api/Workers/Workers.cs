using Quorum.Services.Settings;

namespace Quorum.Api.Workers;

/// <summary>Sends the mail queue (MailOutbox) every <c>Mail:IntervalSeconds</c> seconds. <c>Mail:WorkerEnabled=false</c> turns it off (tests).</summary>
public sealed class MailOutboxWorker(IServiceScopeFactory scopes, IConfiguration configuration, ILogger<MailOutboxWorker> logger) : BackgroundService
{
	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		if (!configuration.GetValue("Mail:WorkerEnabled", true))
			return;
		var interval = TimeSpan.FromSeconds(Math.Max(5, configuration.GetValue("Mail:IntervalSeconds", 30)));
		using var timer = new PeriodicTimer(interval);
		do
		{
			try
			{
				await using var scope = scopes.CreateAsyncScope();
				var processed = await scope.ServiceProvider.GetRequiredService<IMailOutboxProcessor>().ProcessPendingAsync(20, stoppingToken);
				if (processed > 0)
					logger.LogInformation("Mail queue: {Count} messages processed", processed);
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				logger.LogWarning(ex, "A mail queue pass failed");
			}
		}
		while (await timer.WaitForNextTickAsync(stoppingToken));
	}
}

/// <summary>
/// Updates the exchange rates from DolarApi (official, sell) at startup and every <c>ExchangeRate:IntervalHours</c> hours, same as
/// Tecton's CurrencyRateUpdaterService. The day's manual entry takes priority. <c>ExchangeRate:Enabled=false</c> turns it off.
/// </summary>
public sealed class CurrencyRateUpdaterService(IServiceScopeFactory scopes, IConfiguration configuration, ILogger<CurrencyRateUpdaterService> logger) : BackgroundService
{
	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		var settings = ExchangeRateSettings.From(configuration);
		if (!settings.Enabled)
		{
			logger.LogInformation("Automatic exchange rate update turned off (ExchangeRate:Enabled=false)");
			return;
		}
		using var timer = new PeriodicTimer(settings.Interval);
		do
		{
			try
			{
				await using var scope = scopes.CreateAsyncScope();
				var result = await scope.ServiceProvider.GetRequiredService<ICurrencyRateService>().UpdateFromProviderAsync(stoppingToken);
				logger.LogInformation("Exchange rates updated: {Result}", result);
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				logger.LogWarning(ex, "Could not update the exchange rates; retrying in {Interval}", settings.Interval);
			}
		}
		while (await timer.WaitForNextTickAsync(stoppingToken));
	}
}
