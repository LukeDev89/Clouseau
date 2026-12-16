using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Quorum.Model.Horas;
using Quorum.Model.Personas;
using Quorum.Model.Seguridad;
using Quorum.Model.Sistema;
using Quorum.Services.Notificaciones;

namespace Quorum.Services.Horas;

/// <summary>Configuration section "Hours:Reminders".</summary>
public sealed class HoursReminderOptions
{
	public const string SectionName = "Hours:Reminders";

	/// <summary>Null = on, except in the Testing environment.</summary>
	public bool? Enabled { get; set; }

	/// <summary>How often the worker checks (minutes).</summary>
	public int IntervalMinutes { get; set; } = 15;

	/// <summary>Local hour (company time zone) from which the missing hours reminder goes out on the next working day.</summary>
	public int IncompleteHour { get; set; } = 10;

	public bool SubmitReminderEnabled { get; set; } = true;

	/// <summary>Day of the "send your week" reminder.</summary>
	public DayOfWeek SubmitDay { get; set; } = DayOfWeek.Friday;

	/// <summary>Local hour from which the "send your week" reminder goes out.</summary>
	public int SubmitHour { get; set; } = 16;
}

public sealed record ReminderRunResult(int IncompleteReminders, int SubmitReminders);

/// <summary>
/// Reminders by INotifier (bell and, if the person chose so in NotificationPreference, mail): on the next working day, to whoever has working
/// days of the week with missing hours; on the configured afternoon, to whoever has not sent the week. Each one goes out once (HoursReminderLog).
/// </summary>
public interface IHoursReminderService
{
	Task<ReminderRunResult> RunAsync(DateTimeOffset utcNow, CancellationToken cancellationToken = default);
}

public sealed class HoursReminderService(QuorumDbContext db, ICalendarioLaboral calendar, INotifier notifier, IOptions<HoursReminderOptions> options) : IHoursReminderService
{
	public const string KindIncomplete = "horas.recordatorioIncompletas";
	public const string KindSubmit = "horas.recordatorioEnviar";
	public const string LogIncomplete = "incomplete";
	public const string LogSubmit = "submit";

	public async Task<ReminderRunResult> RunAsync(DateTimeOffset utcNow, CancellationToken cancellationToken = default)
	{
		var settings = options.Value;
		var company = await db.Set<CompanyProfile>().AsNoTracking().FirstOrDefaultAsync(cancellationToken) ?? new CompanyProfile();
		var localNow = HoursRules.LocalNow(utcNow, company.Timezone);
		var today = DateOnly.FromDateTime(localNow.DateTime);
		var people = await db.Set<Person>().AsNoTracking()
			.Where(p => p.IsActive && p.HireDate <= today && (p.TerminationDate == null || p.TerminationDate >= today))
			.Select(p => new { p.Id, Users = db.Set<User>().Where(u => u.PersonId == p.Id && u.IsActive).Select(u => u.Id).ToList() })
			.ToListAsync(cancellationToken);
		people = people.Where(p => p.Users.Count > 0).ToList();
		if (people.Count == 0)
			return new ReminderRunResult(0, 0);
		var ids = people.Select(p => p.Id).ToList();

		var incomplete = 0;
		if (company.WorkWeek.Includes(today.DayOfWeek) && localNow.Hour >= settings.IncompleteHour)
		{
			var yesterday = today.AddDays(-1);
			var from = HoursRules.WeekStartOf(yesterday);
			var calendars = await calendar.ObtenerAsync(ids, from, yesterday, cancellationToken);
			var hours = await db.Set<TimeEntry>().AsNoTracking().Where(e => ids.Contains(e.PersonId) && e.Date >= from && e.Date <= yesterday)
				.GroupBy(e => new { e.PersonId, e.Date }).Select(g => new { g.Key.PersonId, g.Key.Date, Hours = g.Sum(e => e.Hours) })
				.ToListAsync(cancellationToken);
			var closedWeeks = await db.Set<Timesheet>().AsNoTracking()
				.Where(t => t.WeekStart == from && ids.Contains(t.PersonId) && (t.Status == TimesheetStatus.Submitted || t.Status == TimesheetStatus.Approved))
				.Select(t => t.PersonId).ToListAsync(cancellationToken);
			var sent = await SentAsync(LogIncomplete, today, cancellationToken);
			foreach (var person in people.Where(p => !sent.Contains(p.Id) && !closedWeeks.Contains(p.Id) && calendars.ContainsKey(p.Id)))
			{
				var byDay = hours.Where(h => h.PersonId == person.Id).ToDictionary(h => h.Date, h => h.Hours);
				var missing = HoursRules.IncompleteDays(calendars[person.Id], byDay, yesterday);
				if (missing.Count == 0)
					continue;
				var days = string.Join(", ", missing.Select(m => m.ToString("dd/MM", System.Globalization.CultureInfo.InvariantCulture)));
				await notifier.NotifyAsync(person.Users, new NotificationMessage(KindIncomplete,
					missing.Count == 1 ? "Te faltan horas de un día" : $"Te faltan horas de {missing.Count} días",
					$"Completá tus horas de: {days}.", $"/horas?semana={from:yyyy-MM-dd}"), cancellationToken);
				db.Add(new HoursReminderLog { PersonId = person.Id, Kind = LogIncomplete, ReferenceDate = today, SentAt = utcNow });
				incomplete++;
			}
			await db.SaveChangesAsync(cancellationToken);
		}

		var submit = 0;
		if (settings.SubmitReminderEnabled && today.DayOfWeek == settings.SubmitDay && localNow.Hour >= settings.SubmitHour)
		{
			var weekStart = HoursRules.WeekStartOf(today);
			var done = await db.Set<Timesheet>().AsNoTracking()
				.Where(t => t.WeekStart == weekStart && ids.Contains(t.PersonId) && (t.Status == TimesheetStatus.Submitted || t.Status == TimesheetStatus.Approved))
				.Select(t => t.PersonId).ToListAsync(cancellationToken);
			var calendars = await calendar.ObtenerAsync(ids, weekStart, weekStart.AddDays(6), cancellationToken);
			var sent = await SentAsync(LogSubmit, weekStart, cancellationToken);
			foreach (var person in people.Where(p => !done.Contains(p.Id) && !sent.Contains(p.Id) && calendars.TryGetValue(p.Id, out var c) && c.HorasEsperadas > 0))
			{
				await notifier.NotifyAsync(person.Users, new NotificationMessage(KindSubmit, "Recordá enviar tu semana",
					"Revisá tus horas y enviá la semana para que la aprueben.", $"/horas?semana={weekStart:yyyy-MM-dd}"), cancellationToken);
				db.Add(new HoursReminderLog { PersonId = person.Id, Kind = LogSubmit, ReferenceDate = weekStart, SentAt = utcNow });
				submit++;
			}
			await db.SaveChangesAsync(cancellationToken);
		}
		return new ReminderRunResult(incomplete, submit);
	}

	private async Task<HashSet<Guid>> SentAsync(string kind, DateOnly reference, CancellationToken cancellationToken) =>
		(await db.Set<HoursReminderLog>().AsNoTracking().Where(r => r.Kind == kind && r.ReferenceDate == reference).Select(r => r.PersonId).ToListAsync(cancellationToken)).ToHashSet();
}

/// <summary>Runs <see cref="IHoursReminderService"/> every <see cref="HoursReminderOptions.IntervalMinutes"/>.</summary>
public sealed class HoursReminderWorker(IServiceScopeFactory scopes, IOptions<HoursReminderOptions> options, IHostEnvironment environment, TimeProvider clock, ILogger<HoursReminderWorker> logger) : BackgroundService
{
	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		if (!(options.Value.Enabled ?? !environment.IsEnvironment("Testing")))
			return;
		using var timer = new PeriodicTimer(TimeSpan.FromMinutes(Math.Max(1, options.Value.IntervalMinutes)));
		do
		{
			try
			{
				await using var scope = scopes.CreateAsyncScope();
				var result = await scope.ServiceProvider.GetRequiredService<IHoursReminderService>().RunAsync(clock.GetUtcNow(), stoppingToken);
				if (result.IncompleteReminders + result.SubmitReminders > 0)
					logger.LogInformation("Hours reminders sent: {Incomplete} missing hours, {Submit} submit week", result.IncompleteReminders, result.SubmitReminders);
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				logger.LogWarning(ex, "Hours reminders run failed");
			}
		}
		while (await timer.WaitForNextTickAsync(stoppingToken));
	}
}
