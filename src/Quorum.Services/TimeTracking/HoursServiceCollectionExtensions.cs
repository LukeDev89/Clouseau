using Microsoft.Extensions.DependencyInjection;

namespace Quorum.Services.TimeTracking;

public static class HoursServiceCollectionExtensions
{
	/// <summary>
	/// Services del módulo TimeTracking. Ya lo invoca Quorum.Api/Program.cs: el módulo registra acá sus services (y workers en la API) sin tocar
	/// archivos compartidos. Los validadores de FluentValidation se registran solos (AddQuorumCore).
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
