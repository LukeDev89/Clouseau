using Quorum.Services.Sistema;

namespace Quorum.Api.Workers;

/// <summary>Envía la cola de correo (MailOutbox) cada <c>Correo:IntervalSeconds</c> segundos. <c>Correo:WorkerEnabled=false</c> lo apaga (pruebas).</summary>
public sealed class MailOutboxWorker(IServiceScopeFactory scopes, IConfiguration configuration, ILogger<MailOutboxWorker> logger) : BackgroundService
{
	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		if (!configuration.GetValue("Correo:WorkerEnabled", true))
			return;
		var interval = TimeSpan.FromSeconds(Math.Max(5, configuration.GetValue("Correo:IntervalSeconds", 30)));
		using var timer = new PeriodicTimer(interval);
		do
		{
			try
			{
				await using var scope = scopes.CreateAsyncScope();
				var processed = await scope.ServiceProvider.GetRequiredService<IMailOutboxProcessor>().ProcessPendingAsync(20, stoppingToken);
				if (processed > 0)
					logger.LogInformation("Cola de correo: {Count} mensajes procesados", processed);
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				logger.LogWarning(ex, "Falló una pasada de la cola de correo");
			}
		}
		while (await timer.WaitForNextTickAsync(stoppingToken));
	}
}

/// <summary>
/// Actualiza las cotizaciones desde DolarApi (oficial, venta) al arrancar y cada <c>ExchangeRate:IntervalHours</c> horas, igual que el
/// CurrencyRateUpdaterService de Tecton. La carga manual del día tiene prioridad. <c>ExchangeRate:Enabled=false</c> lo apaga.
/// </summary>
public sealed class CurrencyRateUpdaterService(IServiceScopeFactory scopes, IConfiguration configuration, ILogger<CurrencyRateUpdaterService> logger) : BackgroundService
{
	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		var settings = ExchangeRateSettings.From(configuration);
		if (!settings.Enabled)
		{
			logger.LogInformation("Actualización automática de cotizaciones apagada (ExchangeRate:Enabled=false)");
			return;
		}
		using var timer = new PeriodicTimer(settings.Interval);
		do
		{
			try
			{
				await using var scope = scopes.CreateAsyncScope();
				var result = await scope.ServiceProvider.GetRequiredService<ICurrencyRateService>().UpdateFromProviderAsync(stoppingToken);
				logger.LogInformation("Cotizaciones actualizadas: {Result}", result);
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				logger.LogWarning(ex, "No se pudieron actualizar las cotizaciones; se reintenta en {Interval}", settings.Interval);
			}
		}
		while (await timer.WaitForNextTickAsync(stoppingToken));
	}
}
