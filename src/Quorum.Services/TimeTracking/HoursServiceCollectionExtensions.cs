using Microsoft.Extensions.DependencyInjection;

namespace Quorum.Services.TimeTracking;

public static class HoursServiceCollectionExtensions
{
	/// <summary>
	/// Services of the TimeTracking module. Already called by Quorum.Api/Program.cs: the module registers its services here (and workers in the API)
	/// without touching shared files. FluentValidation validators register themselves (AddQuorumCore).
	/// </summary>
	public static IServiceCollection AddQuorumHours(this IServiceCollection services)
	{
		services.AddScoped<TimeEntryEngine>();
		services.AddScoped<ITimesheetService, TimesheetService>();
		services.AddScoped<ITimerService, TimerService>();
		services.AddScoped<IApprovalService, ApprovalService>();
		services.AddScoped<IPeriodCloseService, PeriodCloseService>();
		services.AddScoped<IHoursImportService, HoursImportService>();
		services.AddScoped<IHoursReminderService, HoursReminderService>();
		services.AddScoped<IOvertimeCalculator, OvertimeCalculator>();

		// External boards (IExternalHoursPublisher from Boards): queued, published in the background.
		services.AddSingleton<ExternalHoursPublishQueue>();
		services.AddHostedService<ExternalHoursPublishWorker>();

		services.AddOptions<HoursReminderOptions>().BindConfiguration(HoursReminderOptions.SectionName);
		services.AddHostedService<HoursReminderWorker>();
		return services;
	}
}
