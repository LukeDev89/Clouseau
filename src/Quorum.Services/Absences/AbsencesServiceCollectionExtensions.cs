using Microsoft.Extensions.DependencyInjection;

namespace Quorum.Services.Absences;

public static class AbsencesServiceCollectionExtensions
{
	/// <summary>
	/// Absences module services (invoked from Quorum.Api/Program.cs). FluentValidation validators are registered by AddQuorumCore.
	/// </summary>
	public static IServiceCollection AddQuorumAbsences(this IServiceCollection services)
	{
		services.AddScoped<IAbsenceAccess, AbsenceAccess>();
		services.AddScoped<AbsenceApproverFinder>();
		services.AddScoped<AbsenceBalanceCalculator>();
		services.AddScoped<IAbsenceRequestService, AbsenceRequestService>();
		services.AddScoped<IAbsenceConfigurationService, AbsenceConfigurationService>();
		services.AddScoped<IHolidayService, HolidayService>();
		services.AddScoped<ITeamCalendarService, TeamCalendarService>();
		return services;
	}
}
