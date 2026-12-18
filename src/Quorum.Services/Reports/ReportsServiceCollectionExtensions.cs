using Microsoft.Extensions.DependencyInjection;

namespace Quorum.Services.Reports;

public static class ReportsServiceCollectionExtensions
{
	/// <summary>
	/// Reports module services (RAG, operating costs, profitability, hours and the client service report). Already invoked from
	/// Quorum.Api/Program.cs. FluentValidation validators register themselves (AddQuorumCore).
	/// </summary>
	public static IServiceCollection AddQuorumReports(this IServiceCollection services)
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
