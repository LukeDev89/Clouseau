using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Quorum.Contracts.Inventario;
using Quorum.Contracts.Seguridad;
using Quorum.Model.Inventario;
using Quorum.Model.Seguridad;
using Quorum.Services.Notificaciones;

namespace Quorum.Services.Inventario;

/// <summary>Notifies whoever edits the inventory about subscriptions renewing within 30 days (once per renewal date).</summary>
public interface ISubscriptionRenewalReminder
{
	/// <returns>Subscriptions notified.</returns>
	Task<int> SendDueRemindersAsync(CancellationToken cancellationToken = default);
}

public sealed class SubscriptionRenewalReminder(QuorumDbContext db, INotifier notifier, TimeProvider clock) : ISubscriptionRenewalReminder
{
	public async Task<int> SendDueRemindersAsync(CancellationToken cancellationToken = default)
	{
		var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
		var limit = today.AddDays(InventoryRules.RenewalWarningDays);
		var due = await db.Set<SoftwareSubscription>()
			.Where(s => (s.EndDate == null || s.EndDate >= today) && s.RenewalDate != null && s.RenewalDate <= limit
				&& (s.RenewalNotifiedFor == null || s.RenewalNotifiedFor != s.RenewalDate))
			.OrderBy(s => s.RenewalDate)
			.ToListAsync(cancellationToken);
		if (due.Count == 0)
			return 0;
		var editors = await db.Set<User>().AsNoTracking()
			.Where(u => u.IsActive && u.UserRoles.Any(ur => ur.Role.Permissions.Any(p => p.Permission == QuorumPermissions.Inventario.Editar)))
			.Select(u => u.Id).ToListAsync(cancellationToken);
		foreach (var subscription in due)
		{
			var days = SubscriptionRenewalRules.DaysToRenewal(subscription.RenewalDate, today) ?? 0;
			var when = WhenText(days);
			await notifier.NotifyAsync(editors, new NotificationMessage(InventoryNotificationKinds.RenewalSoon,
				$"Renovación de {subscription.Name}: {when}",
				$"Fecha de renovación: {subscription.RenewalDate:dd/MM/yyyy}. Costo: {subscription.Currency} {subscription.Cost:N2}.",
				"/inventario?tab=subscriptions"), cancellationToken);
			subscription.RenewalNotifiedFor = subscription.RenewalDate;
		}
		await db.SaveChangesAsync(cancellationToken);
		return due.Count;
	}

	private static string WhenText(int days)
	{
		if (days < 0)
			return $"venció hace {-days} día(s)";
		return days == 0 ? "vence hoy" : $"vence en {days} día(s)";
	}
}

/// <summary>Checks renewals periodically (Inventario:RenewalCheckHours, 12 by default; 0 turns it off).</summary>
public sealed class SubscriptionRenewalWorker(IServiceScopeFactory scopes, IConfiguration configuration, ILogger<SubscriptionRenewalWorker> logger) : BackgroundService
{
	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		var hours = configuration.GetValue("Inventario:RenewalCheckHours", 12d);
		if (hours <= 0)
			return;
		try
		{
			await Task.Delay(TimeSpan.FromMinutes(2), stoppingToken);
			using var timer = new PeriodicTimer(TimeSpan.FromHours(hours));
			do
			{
				try
				{
					await using var scope = scopes.CreateAsyncScope();
					var sent = await scope.ServiceProvider.GetRequiredService<ISubscriptionRenewalReminder>().SendDueRemindersAsync(stoppingToken);
					if (sent > 0)
						logger.LogInformation("Renewal reminders sent for {Count} subscriptions", sent);
				}
				catch (Exception ex) when (ex is not OperationCanceledException)
				{
					logger.LogError(ex, "Subscription renewal check failed");
				}
			}
			while (await timer.WaitForNextTickAsync(stoppingToken));
		}
		catch (OperationCanceledException)
		{
			// Shutting down.
		}
	}
}
