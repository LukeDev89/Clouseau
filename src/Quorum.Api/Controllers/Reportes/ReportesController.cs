using Microsoft.AspNetCore.Authorization;
using Quorum.Contracts.Comun;
using Quorum.Contracts.Reportes;
using Quorum.Services.Comun;
using Quorum.Services.Reportes;

namespace Quorum.Api.Controllers.Reportes;

/// <summary>
/// Reports (routes under /api/reportes): hours, occupancy, overtime and contract consumption (Reportes.Horas), costs and operating costs
/// (Reportes.Costos), profitability (Reportes.Rentabilidad). The visibility (a manager only sees their projects and people) is applied by the services.
/// </summary>
[Route("api/reportes")]
[Authorize]
public sealed class ReportesController(IReportsService reports, IReportExportService exports, ICurrentUser currentUser) : QuorumControllerBase
{
	private static readonly string[] AnyReport =
	[
		QuorumPermissions.Reportes.Horas, QuorumPermissions.Reportes.Costos, QuorumPermissions.Reportes.Rentabilidad, QuorumPermissions.Rag.Ver,
	];

	[HttpGet("filters")]
	public async Task<ActionResult<ReportFiltersDto>> Filters(CancellationToken cancellationToken)
	{
		EnsureAny();
		return Ok(await reports.FiltersAsync(cancellationToken));
	}

	[HttpGet("overview")]
	public async Task<ActionResult<ReportsOverviewDto>> Overview(CancellationToken cancellationToken)
	{
		EnsureAny();
		return Ok(await reports.OverviewAsync(cancellationToken));
	}

	[HttpGet("hours")]
	[HasPermission(QuorumPermissions.Reportes.Horas)]
	public async Task<ActionResult<HoursReportDto>> Hours([FromQuery] ReportQuery query, CancellationToken cancellationToken) =>
		Ok(await reports.HoursAsync(query, cancellationToken));

	[HttpGet("hours/excel")]
	[HasPermission(QuorumPermissions.Reportes.Horas)]
	public async Task<IActionResult> HoursExcel([FromQuery] ReportQuery query, CancellationToken cancellationToken) =>
		Download(await exports.HoursAsync(query, cancellationToken));

	[HttpGet("occupancy")]
	[HasPermission(QuorumPermissions.Reportes.Horas)]
	public async Task<ActionResult<OccupancyReportDto>> Occupancy([FromQuery] ReportQuery query, CancellationToken cancellationToken) =>
		Ok(await reports.OccupancyAsync(query, cancellationToken));

	[HttpGet("occupancy/excel")]
	[HasPermission(QuorumPermissions.Reportes.Horas)]
	public async Task<IActionResult> OccupancyExcel([FromQuery] ReportQuery query, CancellationToken cancellationToken) =>
		Download(await exports.OccupancyAsync(query, cancellationToken));

	[HttpGet("overtime")]
	[HasPermission(QuorumPermissions.Reportes.Horas)]
	public async Task<ActionResult<OvertimeReportDto>> Overtime([FromQuery] ReportQuery query, CancellationToken cancellationToken) =>
		Ok(await reports.OvertimeAsync(query, cancellationToken));

	[HttpGet("overtime/excel")]
	[HasPermission(QuorumPermissions.Reportes.Horas)]
	public async Task<IActionResult> OvertimeExcel([FromQuery] ReportQuery query, CancellationToken cancellationToken) =>
		Download(await exports.OvertimeAsync(query, cancellationToken));

	[HttpGet("contract-consumption")]
	[HasPermission(QuorumPermissions.Reportes.Horas)]
	public async Task<ActionResult<ContractConsumptionReportDto>> ContractConsumption([FromQuery] ReportQuery query, CancellationToken cancellationToken) =>
		Ok(await reports.ContractConsumptionAsync(query, cancellationToken));

	[HttpGet("contract-consumption/excel")]
	[HasPermission(QuorumPermissions.Reportes.Horas)]
	public async Task<IActionResult> ContractConsumptionExcel([FromQuery] ReportQuery query, CancellationToken cancellationToken) =>
		Download(await exports.ContractConsumptionAsync(query, cancellationToken));

	[HttpGet("costs")]
	[HasPermission(QuorumPermissions.Reportes.Costos)]
	public async Task<ActionResult<CostReportDto>> Costs([FromQuery] ReportQuery query, CancellationToken cancellationToken) =>
		Ok(await reports.CostsAsync(query, cancellationToken));

	[HttpGet("costs/excel")]
	[HasPermission(QuorumPermissions.Reportes.Costos)]
	public async Task<IActionResult> CostsExcel([FromQuery] ReportQuery query, CancellationToken cancellationToken) =>
		Download(await exports.CostsAsync(query, cancellationToken));

	[HttpGet("profitability")]
	[HasPermission(QuorumPermissions.Reportes.Rentabilidad)]
	public async Task<ActionResult<ProfitabilityReportDto>> Profitability([FromQuery] ReportQuery query, CancellationToken cancellationToken) =>
		Ok(await reports.ProfitabilityAsync(query, cancellationToken));

	[HttpGet("profitability/excel")]
	[HasPermission(QuorumPermissions.Reportes.Rentabilidad)]
	public async Task<IActionResult> ProfitabilityExcel([FromQuery] ReportQuery query, CancellationToken cancellationToken) =>
		Download(await exports.ProfitabilityAsync(query, cancellationToken));

	private void EnsureAny()
	{
		if (!AnyReport.Any(currentUser.HasPermission))
			throw new ForbiddenException();
	}

	private FileContentResult Download(ReportFile file) => File(file.Content, file.ContentType, file.FileName);
}

/// <summary>Operating costs (OverheadCost): monthly, general or of a project. Reportes.Costos.</summary>
[Route("api/reportes/overhead")]
[HasPermission(QuorumPermissions.Reportes.Costos)]
public sealed class OverheadController(IOverheadCostService overhead, IReportExportService exports) : QuorumControllerBase
{
	[HttpGet]
	public async Task<ActionResult<PagedResult<OverheadCostDto>>> List([FromQuery] OverheadCostQuery query, CancellationToken cancellationToken) =>
		Ok(await overhead.ListAsync(query, cancellationToken));

	[HttpGet("excel")]
	public async Task<IActionResult> Excel([FromQuery] OverheadCostQuery query, CancellationToken cancellationToken)
	{
		var file = await exports.OverheadAsync(query, cancellationToken);
		return File(file.Content, file.ContentType, file.FileName);
	}

	[HttpPost]
	public async Task<ActionResult<OverheadCostDto>> Create([FromBody] SaveOverheadCostRequest request, CancellationToken cancellationToken) =>
		Ok(await overhead.CreateAsync(request, cancellationToken));

	[HttpPut("{id:guid}")]
	public async Task<ActionResult<OverheadCostDto>> Update(Guid id, [FromBody] SaveOverheadCostRequest request, CancellationToken cancellationToken) =>
		Ok(await overhead.UpdateAsync(id, request, cancellationToken));

	[HttpDelete("{id:guid}")]
	public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
	{
		await overhead.DeleteAsync(id, cancellationToken);
		return NoContent();
	}
}

/// <summary>Client service sheet per contract and month (Reportes.Horas). The signed download link of the mail needs no session.</summary>
[Route("api/reportes/service-report")]
public sealed class ServiceReportController(IServiceReportService serviceReport) : QuorumControllerBase
{
	[HttpGet]
	[HasPermission(QuorumPermissions.Reportes.Horas)]
	public async Task<ActionResult<ServiceReportDto>> Get([FromQuery] ServiceReportQuery query, CancellationToken cancellationToken) =>
		Ok(await serviceReport.GetAsync(query, cancellationToken));

	[HttpGet("pdf")]
	[HasPermission(QuorumPermissions.Reportes.Horas)]
	public async Task<IActionResult> Pdf([FromQuery] ServiceReportQuery query, CancellationToken cancellationToken) =>
		Download(await serviceReport.PdfAsync(query, cancellationToken));

	[HttpGet("excel")]
	[HasPermission(QuorumPermissions.Reportes.Horas)]
	public async Task<IActionResult> Excel([FromQuery] ServiceReportQuery query, CancellationToken cancellationToken) =>
		Download(await serviceReport.ExcelAsync(query, cancellationToken));

	[HttpPost("send")]
	[HasPermission(QuorumPermissions.Reportes.Horas)]
	public async Task<ActionResult<ServiceReportSendResultDto>> Send([FromBody] ServiceReportQuery request, CancellationToken cancellationToken) =>
		Ok(await serviceReport.SendAsync(request, $"{Request.Scheme}://{Request.Host}{Request.PathBase}", cancellationToken));

	[HttpGet("download/{token}")]
	[AllowAnonymous]
	public async Task<IActionResult> Download(string token, CancellationToken cancellationToken) =>
		Download(await serviceReport.PdfFromLinkAsync(token, cancellationToken));

	private FileContentResult Download(ReportFile file) => File(file.Content, file.ContentType, file.FileName);
}

/// <summary>Weekly RAG per project (routes under /api/reportes/rag).</summary>
[Route("api/reportes/rag")]
[Authorize]
public sealed class RagController(IRagService rag, IReportExportService exports, ICurrentUser currentUser) : QuorumControllerBase
{
	[HttpGet("factors")]
	public async Task<ActionResult<IReadOnlyList<RagFactorDto>>> Factors(CancellationToken cancellationToken)
	{
		if (!currentUser.HasPermission(QuorumPermissions.Rag.Ver) && !currentUser.HasPermission(QuorumPermissions.Rag.Configurar))
			throw new ForbiddenException();
		return Ok(await rag.FactorsAsync(cancellationToken));
	}

	[HttpPost("factors")]
	[HasPermission(QuorumPermissions.Rag.Configurar)]
	public async Task<ActionResult<RagFactorDto>> CreateFactor([FromBody] SaveRagFactorRequest request, CancellationToken cancellationToken) =>
		Ok(await rag.CreateFactorAsync(request, cancellationToken));

	[HttpPut("factors/{id:guid}")]
	[HasPermission(QuorumPermissions.Rag.Configurar)]
	public async Task<ActionResult<RagFactorDto>> UpdateFactor(Guid id, [FromBody] SaveRagFactorRequest request, CancellationToken cancellationToken) =>
		Ok(await rag.UpdateFactorAsync(id, request, cancellationToken));

	[HttpDelete("factors/{id:guid}")]
	[HasPermission(QuorumPermissions.Rag.Configurar)]
	public async Task<IActionResult> DeleteFactor(Guid id, CancellationToken cancellationToken)
	{
		await rag.DeleteFactorAsync(id, cancellationToken);
		return NoContent();
	}

	[HttpGet("portfolio")]
	[HasPermission(QuorumPermissions.Rag.Ver)]
	public async Task<ActionResult<RagPortfolioDto>> Portfolio([FromQuery] RagPortfolioQuery query, CancellationToken cancellationToken) =>
		Ok(await rag.PortfolioAsync(query, cancellationToken));

	[HttpGet("portfolio/excel")]
	[HasPermission(QuorumPermissions.Rag.Ver)]
	public async Task<IActionResult> PortfolioExcel([FromQuery] RagPortfolioQuery query, CancellationToken cancellationToken)
	{
		var file = await exports.RagPortfolioAsync(query, cancellationToken);
		return File(file.Content, file.ContentType, file.FileName);
	}

	[HttpGet("projects/{projectId:guid}/weeks/{weekStart}")]
	[HasPermission(QuorumPermissions.Rag.Ver)]
	public async Task<ActionResult<RagReportDto>> Get(Guid projectId, DateOnly weekStart, CancellationToken cancellationToken) =>
		Ok(await rag.GetAsync(projectId, weekStart, cancellationToken));

	[HttpPut("projects/{projectId:guid}/weeks/{weekStart}")]
	[HasPermission(QuorumPermissions.Rag.Editar)]
	public async Task<ActionResult<RagReportDto>> Save(Guid projectId, DateOnly weekStart, [FromBody] SaveRagReportRequest request, CancellationToken cancellationToken) =>
		Ok(await rag.SaveAsync(projectId, weekStart, request, cancellationToken));

	[HttpPost("projects/{projectId:guid}/weeks/{weekStart}/publish")]
	[HasPermission(QuorumPermissions.Rag.Editar)]
	public async Task<ActionResult<RagPublishResultDto>> Publish(Guid projectId, DateOnly weekStart, CancellationToken cancellationToken) =>
		Ok(await rag.PublishAsync(projectId, weekStart, cancellationToken));

	[HttpGet("projects/{projectId:guid}/history")]
	[HasPermission(QuorumPermissions.Rag.Ver)]
	public async Task<ActionResult<IReadOnlyList<RagHistoryPointDto>>> History(Guid projectId, [FromQuery] int weeks = 26, CancellationToken cancellationToken = default) =>
		Ok(await rag.HistoryAsync(projectId, weeks, cancellationToken));
}
