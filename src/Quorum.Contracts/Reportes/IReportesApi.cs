using Quorum.Contracts.Comun;
using Refit;

namespace Quorum.Contracts.Reportes;

/// <summary>
/// Reports API (routes under /api/reportes): filters, hours, occupancy, overtime, contract consumption, costs, profitability, operating costs and
/// the client service report. Excel and PDF exports come back as files (HttpContent).
/// </summary>
[QuorumApi]
public interface IReportesApi
{
	[Get("/api/reportes/filters")]
	Task<ReportFiltersDto> FiltersAsync(CancellationToken cancellationToken = default);

	[Get("/api/reportes/overview")]
	Task<ReportsOverviewDto> OverviewAsync(CancellationToken cancellationToken = default);

	[Get("/api/reportes/hours")]
	Task<HoursReportDto> HoursAsync([Query] ReportQuery query, CancellationToken cancellationToken = default);

	[Get("/api/reportes/hours/excel")]
	Task<HttpContent> HoursExcelAsync([Query] ReportQuery query, CancellationToken cancellationToken = default);

	[Get("/api/reportes/occupancy")]
	Task<OccupancyReportDto> OccupancyAsync([Query] ReportQuery query, CancellationToken cancellationToken = default);

	[Get("/api/reportes/occupancy/excel")]
	Task<HttpContent> OccupancyExcelAsync([Query] ReportQuery query, CancellationToken cancellationToken = default);

	[Get("/api/reportes/overtime")]
	Task<OvertimeReportDto> OvertimeAsync([Query] ReportQuery query, CancellationToken cancellationToken = default);

	[Get("/api/reportes/overtime/excel")]
	Task<HttpContent> OvertimeExcelAsync([Query] ReportQuery query, CancellationToken cancellationToken = default);

	[Get("/api/reportes/contract-consumption")]
	Task<ContractConsumptionReportDto> ContractConsumptionAsync([Query] ReportQuery query, CancellationToken cancellationToken = default);

	[Get("/api/reportes/contract-consumption/excel")]
	Task<HttpContent> ContractConsumptionExcelAsync([Query] ReportQuery query, CancellationToken cancellationToken = default);

	[Get("/api/reportes/costs")]
	Task<CostReportDto> CostsAsync([Query] ReportQuery query, CancellationToken cancellationToken = default);

	[Get("/api/reportes/costs/excel")]
	Task<HttpContent> CostsExcelAsync([Query] ReportQuery query, CancellationToken cancellationToken = default);

	[Get("/api/reportes/profitability")]
	Task<ProfitabilityReportDto> ProfitabilityAsync([Query] ReportQuery query, CancellationToken cancellationToken = default);

	[Get("/api/reportes/profitability/excel")]
	Task<HttpContent> ProfitabilityExcelAsync([Query] ReportQuery query, CancellationToken cancellationToken = default);

	[Get("/api/reportes/overhead")]
	Task<PagedResult<OverheadCostDto>> OverheadListAsync([Query] OverheadCostQuery query, CancellationToken cancellationToken = default);

	[Get("/api/reportes/overhead/excel")]
	Task<HttpContent> OverheadExcelAsync([Query] OverheadCostQuery query, CancellationToken cancellationToken = default);

	[Post("/api/reportes/overhead")]
	Task<OverheadCostDto> OverheadCreateAsync([Body] SaveOverheadCostRequest request, CancellationToken cancellationToken = default);

	[Put("/api/reportes/overhead/{id}")]
	Task<OverheadCostDto> OverheadUpdateAsync(Guid id, [Body] SaveOverheadCostRequest request, CancellationToken cancellationToken = default);

	[Delete("/api/reportes/overhead/{id}")]
	Task OverheadDeleteAsync(Guid id, CancellationToken cancellationToken = default);

	[Get("/api/reportes/service-report")]
	Task<ServiceReportDto> ServiceReportAsync([Query] ServiceReportQuery query, CancellationToken cancellationToken = default);

	[Get("/api/reportes/service-report/pdf")]
	Task<HttpContent> ServiceReportPdfAsync([Query] ServiceReportQuery query, CancellationToken cancellationToken = default);

	[Get("/api/reportes/service-report/excel")]
	Task<HttpContent> ServiceReportExcelAsync([Query] ServiceReportQuery query, CancellationToken cancellationToken = default);

	[Post("/api/reportes/service-report/send")]
	Task<ServiceReportSendResultDto> ServiceReportSendAsync([Body] ServiceReportQuery request, CancellationToken cancellationToken = default);
}

/// <summary>
/// RAG API (routes under /api/reportes/rag): factors, weekly report per project, history and portfolio. The week goes in the route as
/// yyyy-MM-dd (any day of the week: the server normalizes it to the Monday).
/// </summary>
[QuorumApi]
public interface IRagApi
{
	[Get("/api/reportes/rag/factors")]
	Task<IReadOnlyList<RagFactorDto>> FactorsAsync(CancellationToken cancellationToken = default);

	[Post("/api/reportes/rag/factors")]
	Task<RagFactorDto> CreateFactorAsync([Body] SaveRagFactorRequest request, CancellationToken cancellationToken = default);

	[Put("/api/reportes/rag/factors/{id}")]
	Task<RagFactorDto> UpdateFactorAsync(Guid id, [Body] SaveRagFactorRequest request, CancellationToken cancellationToken = default);

	[Delete("/api/reportes/rag/factors/{id}")]
	Task DeleteFactorAsync(Guid id, CancellationToken cancellationToken = default);

	[Get("/api/reportes/rag/portfolio")]
	Task<RagPortfolioDto> PortfolioAsync([Query] RagPortfolioQuery query, CancellationToken cancellationToken = default);

	[Get("/api/reportes/rag/portfolio/excel")]
	Task<HttpContent> PortfolioExcelAsync([Query] RagPortfolioQuery query, CancellationToken cancellationToken = default);

	[Get("/api/reportes/rag/projects/{projectId}/weeks/{weekStart}")]
	Task<RagReportDto> GetAsync(Guid projectId, string weekStart, CancellationToken cancellationToken = default);

	[Put("/api/reportes/rag/projects/{projectId}/weeks/{weekStart}")]
	Task<RagReportDto> SaveAsync(Guid projectId, string weekStart, [Body] SaveRagReportRequest request, CancellationToken cancellationToken = default);

	[Post("/api/reportes/rag/projects/{projectId}/weeks/{weekStart}/publish")]
	Task<RagPublishResultDto> PublishAsync(Guid projectId, string weekStart, CancellationToken cancellationToken = default);

	[Get("/api/reportes/rag/projects/{projectId}/history")]
	Task<IReadOnlyList<RagHistoryPointDto>> HistoryAsync(Guid projectId, [Query] int weeks = 26, CancellationToken cancellationToken = default);
}
