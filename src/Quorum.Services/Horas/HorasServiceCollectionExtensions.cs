using Microsoft.Extensions.DependencyInjection;

namespace Quorum.Services.Horas;

public static class HorasServiceCollectionExtensions
{
	/// <summary>
	/// Servicios del módulo Horas. Ya lo invoca Quorum.Api/Program.cs: el módulo registra acá sus servicios (y workers en la API) sin tocar
	/// archivos compartidos. Los validadores de FluentValidation se registran solos (AddQuorumCore).
	/// </summary>
	public static IServiceCollection AddQuorumHoras(this IServiceCollection services)
	{
		services.AddScoped<TimeEntryEngine>();
		services.AddScoped<ITimesheetService, TimesheetService>();
		services.AddScoped<ITimerService, TimerService>();
		services.AddScoped<IApprovalService, ApprovalService>();
		services.AddScoped<IPeriodCloseService, PeriodCloseService>();
		services.AddScoped<IHoursImportService, HoursImportService>();
		services.AddScoped<IHoursReminderService, HoursReminderService>();
		services.AddScoped<IOvertimeCalculator, OvertimeCalculator>();

		// External boards (IPublicadorDeHorasExternas from Tableros): queued, published in the background.
		services.AddSingleton<ExternalHoursPublishQueue>();
		services.AddHostedService<ExternalHoursPublishWorker>();

		services.AddOptions<HoursReminderOptions>().BindConfiguration(HoursReminderOptions.SectionName);
		services.AddHostedService<HoursReminderWorker>();
		return services;
	}
}
