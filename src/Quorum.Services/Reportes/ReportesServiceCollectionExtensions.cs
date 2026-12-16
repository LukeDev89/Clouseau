using Microsoft.Extensions.DependencyInjection;

namespace Quorum.Services.Reportes;

public static class ReportesServiceCollectionExtensions
{
	/// <summary>
	/// Reports module services (RAG, operating costs, profitability, hours and the client service report). Already invoked from
	/// Quorum.Api/Program.cs. FluentValidation validators register themselves (AddQuorumCore).
	/// </summary>
	public static IServiceCollection AddQuorumReportes(this IServiceCollection services)
	{
		services.AddScoped<IReportAccessService, ReportAccessService>();
		services.AddScoped<IReportDataLoader, ReportDataLoader>();
		services.AddScoped<IReportsService, ReportsService>();
		services.AddScoped<IReportExportService, ReportExportService>();
		services.AddScoped<IOverheadCostService, OverheadCostService>();
		services.AddScoped<IRagService, RagService>();
		services.AddScoped<IServiceReportService, ServiceReportService>();
		return services;
	}
}
