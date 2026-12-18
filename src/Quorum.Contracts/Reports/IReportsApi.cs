using Quorum.Contracts.Common;
using Refit;

namespace Quorum.Contracts.Reports;

/// <summary>
/// Reports API (routes under /api/reports): filters, hours, occupancy, overtime, contract consumption, costs, profitability, operating costs and
/// the client service report. Excel and PDF exports come back as files (HttpContent).
/// </summary>
[QuorumApi]
public interface IReportsApi
{
	[Get("/api/reports/filters")]
	Task<ReportFiltersDto> FiltersAsync(CancellationToken cancellationToken = default);

	[Get("/api/reports/overview")]
	Task<ReportsOverviewDto> OverviewAsync(CancellationToken cancellationToken = default);

	[Get("/api/reports/hours")]
	Task<HoursReportDto> HoursAsync([Query] ReportQuery query, CancellationToken cancellationToken = default);

	[Get("/api/reports/hours/excel")]
	Task<HttpContent> HoursExcelAsync([Query] ReportQuery query, CancellationToken cancellationToken = default);

	[Get("/api/reports/occupancy")]
	Task<OccupancyReportDto> OccupancyAsync([Query] ReportQuery query, CancellationToken cancellationToken = default);

	[Get("/api/reports/occupancy/excel")]
	Task<HttpContent> OccupancyExcelAsync([Query] ReportQuery query, CancellationToken cancellationToken = default);

	[Get("/api/reports/overtime")]
	Task<OvertimeReportDto> OvertimeAsync([Query] ReportQuery query, CancellationToken cancellationToken = default);

	[Get("/api/reports/overtime/excel")]
	Task<HttpContent> OvertimeExcelAsync([Query] ReportQuery query, CancellationToken cancellationToken = default);

	[Get("/api/reports/contract-consumption")]
	Task<ContractConsumptionReportDto> ContractConsumptionAsync([Query] ReportQuery query, CancellationToken cancellationToken = default);

	[Get("/api/reports/contract-consumption/excel")]
	Task<HttpContent> ContractConsumptionExcelAsync([Query] ReportQuery query, CancellationToken cancellationToken = default);

	[Get("/api/reports/costs")]
	Task<CostReportDto> CostsAsync([Query] ReportQuery query, CancellationToken cancellationToken = default);

	[Get("/api/reports/costs/excel")]
	Task<HttpContent> CostsExcelAsync([Query] ReportQuery query, CancellationToken cancellationToken = default);

	[Get("/api/reports/profitability")]
	Task<ProfitabilityReportDto> ProfitabilityAsync([Query] ReportQuery query, CancellationToken cancellationToken = default);

	[Get("/api/reports/profitability/excel")]
	Task<HttpContent> ProfitabilityExcelAsync([Query] ReportQuery query, CancellationToken cancellationToken = default);

	[Get("/api/reports/overhead")]
	Task<PagedResult<OverheadCostDto>> OverheadListAsync([Query] OverheadCostQuery query, CancellationToken cancellationToken = default);

	[Get("/api/reports/overhead/excel")]
	Task<HttpContent> OverheadExcelAsync([Query] OverheadCostQuery query, CancellationToken cancellationToken = default);

	[Post("/api/reports/overhead")]
	Task<OverheadCostDto> OverheadCreateAsync([Body] SaveOverheadCostRequest request, CancellationToken cancellationToken = default);

	[Put("/api/reports/overhead/{id}")]
	Task<OverheadCostDto> OverheadUpdateAsync(Guid id, [Body] SaveOverheadCostRequest request, CancellationToken cancellationToken = default);

	[Delete("/api/reports/overhead/{id}")]
	Task OverheadDeleteAsync(Guid id, CancellationToken cancellationToken = default);

	[Get("/api/reports/service-report")]
	Task<ServiceReportDto> ServiceReportAsync([Query] ServiceReportQuery query, CancellationToken cancellationToken = default);

	[Get("/api/reports/service-report/pdf")]
	Task<HttpContent> ServiceReportPdfAsync([Query] ServiceReportQuery query, CancellationToken cancellationToken = default);

	[Get("/api/reports/service-report/excel")]
	Task<HttpContent> ServiceReportExcelAsync([Query] ServiceReportQuery query, CancellationToken cancellationToken = default);

	[Post("/api/reports/service-report/send")]
	Task<ServiceReportSendResultDto> ServiceReportSendAsync([Body] ServiceReportQuery request, CancellationToken cancellationToken = default);
}

/// <summary>
/// RAG API (routes under /api/reports/rag): factors, weekly report per project, history and portfolio. The week goes in the route as
/// yyyy-MM-dd (any day of the week: the server normalizes it to the Monday).
/// </summary>
[QuorumApi]
public interface IRagApi
{
	[Get("/api/reports/rag/factors")]
	Task<IReadOnlyList<RagFactorDto>> FactorsAsync(CancellationToken cancellationToken = default);

	[Post("/api/reports/rag/factors")]
	Task<RagFactorDto> CreateFactorAsync([Body] SaveRagFactorRequest request, CancellationToken cancellationToken = default);

	[Put("/api/reports/rag/factors/{id}")]
	Task<RagFactorDto> UpdateFactorAsync(Guid id, [Body] SaveRagFactorRequest request, CancellationToken cancellationToken = default);

	[Delete("/api/reports/rag/factors/{id}")]
	Task DeleteFactorAsync(Guid id, CancellationToken cancellationToken = default);

	[Get("/api/reports/rag/portfolio")]
	Task<RagPortfolioDto> PortfolioAsync([Query] RagPortfolioQuery query, CancellationToken cancellationToken = default);

	[Get("/api/reports/rag/portfolio/excel")]
	Task<HttpContent> PortfolioExcelAsync([Query] RagPortfolioQuery query, CancellationToken cancellationToken = default);

	[Get("/api/reports/rag/projects/{projectId}/weeks/{weekStart}")]
	Task<RagReportDto> GetAsync(Guid projectId, string weekStart, CancellationToken cancellationToken = default);

	[Put("/api/reports/rag/projects/{projectId}/weeks/{weekStart}")]
	Task<RagReportDto> SaveAsync(Guid projectId, string weekStart, [Body] SaveRagReportRequest request, CancellationToken cancellationToken = default);

	[Post("/api/reports/rag/projects/{projectId}/weeks/{weekStart}/publish")]
	Task<RagPublishResultDto> PublishAsync(Guid projectId, string weekStart, CancellationToken cancellationToken = default);

	[Get("/api/reports/rag/projects/{projectId}/history")]
	Task<IReadOnlyList<RagHistoryPointDto>> HistoryAsync(Guid projectId, [Query] int weeks = 26, CancellationToken cancellationToken = default);
}
