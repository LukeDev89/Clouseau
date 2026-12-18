using Quorum.Contracts.Reports;

namespace Quorum.Services.Reports;

/// <summary>File produced by an export.</summary>
public sealed record ReportFile(string FileName, string ContentType, byte[] Content);

/// <summary>Excel version of every report (same query, same visibility). Headers in Spanish: the default language of the product.</summary>
public interface IReportExportService
{
	Task<ReportFile> HoursAsync(ReportQuery query, CancellationToken cancellationToken = default);
	Task<ReportFile> OccupancyAsync(ReportQuery query, CancellationToken cancellationToken = default);
	Task<ReportFile> OvertimeAsync(ReportQuery query, CancellationToken cancellationToken = default);
	Task<ReportFile> ContractConsumptionAsync(ReportQuery query, CancellationToken cancellationToken = default);
	Task<ReportFile> CostsAsync(ReportQuery query, CancellationToken cancellationToken = default);
	Task<ReportFile> ProfitabilityAsync(ReportQuery query, CancellationToken cancellationToken = default);
	Task<ReportFile> OverheadAsync(OverheadCostQuery query, CancellationToken cancellationToken = default);
	Task<ReportFile> RagPortfolioAsync(RagPortfolioQuery query, CancellationToken cancellationToken = default);
}

public sealed class ReportExportService(IReportsService reports, IOverheadCostService overhead, IRagService rag) : IReportExportService
{
	public async Task<ReportFile> HoursAsync(ReportQuery query, CancellationToken cancellationToken = default)
	{
		var report = await reports.HoursAsync(query, cancellationToken);
		var (first, second) = report.GroupBy switch
		{
			ReportsService.GroupByOptions.Person => ("Persona", (string?)null),
			ReportsService.GroupByOptions.Activity => ("Actividad", null),
			ReportsService.GroupByOptions.ProjectPerson => ("Proyecto", "Persona"),
			ReportsService.GroupByOptions.PersonActivity => ("Persona", "Actividad"),
			_ => ("Proyecto", null),
		};
		var columns = new List<ExcelColumn<HoursRowDto>> { new(first, r => r.Label) };
		if (second is not null)
			columns.Add(new(second, r => r.SecondaryLabel));
		columns.Add(new("Horas", r => r.Hours, ExcelWorkbook.Hours));
		columns.Add(new("Facturables", r => r.BillableHours, ExcelWorkbook.Hours));
		columns.Add(new("% del total", r => r.SharePercent, ExcelWorkbook.Percent));
		using var book = new ExcelWorkbook().Sheet("Horas", Title("Horas", query), report.Rows, [.. columns]);
		return File("horas", query, book);
	}

	public async Task<ReportFile> OccupancyAsync(ReportQuery query, CancellationToken cancellationToken = default)
	{
		var report = await reports.OccupancyAsync(query, cancellationToken);
		using var book = new ExcelWorkbook().Sheet("Ocupación", Title("Ocupación", query), report.Rows,
			new ExcelColumn<OccupancyRowDto>("Persona", r => r.PersonName),
			new("Mes", r => r.Month.ToString("yyyy-MM")),
			new("Esperadas", r => r.CapacityHours, ExcelWorkbook.Hours),
			new("Ausencias", r => r.AbsenceHours, ExcelWorkbook.Hours),
			new("Trabajadas", r => r.Hours, ExcelWorkbook.Hours),
			new("Facturables", r => r.BillableHours, ExcelWorkbook.Hours),
			new("Ocupación %", r => r.OccupancyPercent, ExcelWorkbook.Percent));
		return File("ocupacion", query, book);
	}

	public async Task<ReportFile> OvertimeAsync(ReportQuery query, CancellationToken cancellationToken = default)
	{
		var report = await reports.OvertimeAsync(query, cancellationToken);
		var days = report.Rows.SelectMany(r => r.Days.Select(d => (r.PersonName, Day: d))).ToList();
		using var book = new ExcelWorkbook()
			.Sheet("Horas extra", Title("Horas extra", query), report.Rows,
				new ExcelColumn<OvertimeRowDto>("Persona", r => r.PersonName),
				new("Exceso en días hábiles", r => r.WorkingDayExcess, ExcelWorkbook.Hours),
				new("Horas en días no hábiles", r => r.NonWorkingDayHours, ExcelWorkbook.Hours),
				new("Total", r => r.TotalOvertime, ExcelWorkbook.Hours))
			.Sheet("Detalle", days,
				new ExcelColumn<(string PersonName, OvertimeDayDto Day)>("Persona", r => r.PersonName),
				new("Fecha", r => r.Day.Date),
				new("Tipo de día", r => DayTypeText(r.Day.DayType)),
				new("Esperadas", r => r.Day.ExpectedHours, ExcelWorkbook.Hours),
				new("Trabajadas", r => r.Day.Hours, ExcelWorkbook.Hours),
				new("Extra", r => r.Day.OvertimeHours, ExcelWorkbook.Hours));
		return File("horas-extra", query, book);
	}

	public async Task<ReportFile> ContractConsumptionAsync(ReportQuery query, CancellationToken cancellationToken = default)
	{
		var report = await reports.ContractConsumptionAsync(query, cancellationToken);
		using var book = new ExcelWorkbook().Sheet("Consumo", $"Consumo de contratos {report.Month:yyyy-MM}", report.Rows,
			new ExcelColumn<ContractConsumptionRowDto>("Cliente", r => r.ClientName),
			new("Contrato", r => r.ContractName),
			new("Modalidad", r => r.BillingMode),
			new("Horas contratadas", r => r.ContractedHours, ExcelWorkbook.Hours),
			new("Horas del mes", r => r.Hours, ExcelWorkbook.Hours),
			new("Consumido %", r => r.ConsumedPercent, ExcelWorkbook.Percent),
			new("Mes transcurrido %", r => r.MonthElapsedPercent, ExcelWorkbook.Percent),
			new("Desvío (pp)", r => r.DeviationPoints, ExcelWorkbook.Percent),
			new("Estado", r => StatusText(r.Status)),
			new("Horas totales", r => r.TotalHours, ExcelWorkbook.Hours),
			new("Acumuladas", r => r.AccumulatedHours, ExcelWorkbook.Hours));
		return new ReportFile($"consumo-contratos-{report.Month:yyyy-MM}.xlsx", ExcelWorkbook.ContentType, book.ToBytes());
	}

	public async Task<ReportFile> CostsAsync(ReportQuery query, CancellationToken cancellationToken = default)
	{
		var report = await reports.CostsAsync(query, cancellationToken);
		using var book = new ExcelWorkbook().Sheet("Costos", Title($"Costo de horas ({report.Currency})", query), report.Rows,
			new ExcelColumn<CostRowDto>("Persona", r => r.PersonName),
			new("Proyecto", r => r.ProjectName),
			new("Horas", r => r.Hours, ExcelWorkbook.Hours),
			new("Costo hora promedio", r => r.AverageHourCost, ExcelWorkbook.Money),
			new("Costo", r => r.Cost, ExcelWorkbook.Money),
			new("Sin costo cargado", r => r.MissingCost));
		return File("costos", query, book);
	}

	public async Task<ReportFile> ProfitabilityAsync(ReportQuery query, CancellationToken cancellationToken = default)
	{
		var report = await reports.ProfitabilityAsync(query, cancellationToken);
		var byClient = report.GroupBy == ReportsService.GroupByOptions.Client;
		var monthly = report.Rows.SelectMany(r => r.Months.Where(m => m.Hours != 0 || m.Revenue != 0 || m.TotalCost != 0).Select(m => (r.Name, Month: m))).ToList();
		using var book = new ExcelWorkbook()
			.Sheet("Acumulado", Title($"Rentabilidad ({report.Currency})", query), report.Rows.Append(Total(report)),
				new ExcelColumn<ProfitabilityRowDto>(byClient ? "Cliente" : "Proyecto", r => r.Name),
				new("Horas", r => r.Hours, ExcelWorkbook.Hours),
				new("Venta", r => r.Revenue, ExcelWorkbook.Money),
				new("Costo de horas", r => r.HourCost, ExcelWorkbook.Money),
				new("Overhead directo", r => r.DirectOverhead, ExcelWorkbook.Money),
				new("Overhead general", r => r.GeneralOverhead, ExcelWorkbook.Money),
				new("Costo total", r => r.TotalCost, ExcelWorkbook.Money),
				new("Margen", r => r.Margin, ExcelWorkbook.Money),
				new("Margen %", r => r.MarginPercent, ExcelWorkbook.Percent))
			.Sheet("Por mes", monthly,
				new ExcelColumn<(string Name, ProfitabilityMonthDto Month)>(byClient ? "Cliente" : "Proyecto", r => r.Name),
				new("Mes", r => r.Month.Month.ToString("yyyy-MM")),
				new("Horas", r => r.Month.Hours, ExcelWorkbook.Hours),
				new("Venta", r => r.Month.Revenue, ExcelWorkbook.Money),
				new("Costo total", r => r.Month.TotalCost, ExcelWorkbook.Money),
				new("Margen", r => r.Month.Margin, ExcelWorkbook.Money),
				new("Margen %", r => r.Month.MarginPercent, ExcelWorkbook.Percent));
		return File("rentabilidad", query, book);
	}

	public async Task<ReportFile> OverheadAsync(OverheadCostQuery query, CancellationToken cancellationToken = default)
	{
		var rows = await overhead.AllAsync(query, cancellationToken);
		using var book = new ExcelWorkbook().Sheet("Costos operativos", rows,
			new ExcelColumn<OverheadCostDto>("Mes", r => r.Month.ToString("yyyy-MM")),
			new("Categoría", r => r.Category),
			new("Descripción", r => r.Description),
			new("Proyecto", r => r.ProjectName ?? "General"),
			new("Importe", r => r.Amount, ExcelWorkbook.Money),
			new("Moneda", r => r.Currency));
		return new ReportFile("costos-operativos.xlsx", ExcelWorkbook.ContentType, book.ToBytes());
	}

	public async Task<ReportFile> RagPortfolioAsync(RagPortfolioQuery query, CancellationToken cancellationToken = default)
	{
		var portfolio = await rag.PortfolioAsync(query, cancellationToken);
		using var book = new ExcelWorkbook().Sheet("Portafolio RAG", portfolio.Items,
			new ExcelColumn<RagPortfolioItemDto>("Código", r => r.Code),
			new("Proyecto", r => r.Name),
			new("Cliente", r => r.ClientName),
			new("Gestor", r => r.ManagerName),
			new("Semana", r => r.LastWeekStart),
			new("Estado RAG", r => StatusText(r.CurrentStatus)),
			new("Anterior", r => StatusText(r.PreviousStatus)),
			new("Tendencia", r => TrendText(r.Trend)),
			new("Publicado", r => r.IsPublished));
		return new ReportFile("portafolio-rag.xlsx", ExcelWorkbook.ContentType, book.ToBytes());
	}

	private static ProfitabilityRowDto Total(ProfitabilityReportDto report) => new(Guid.Empty, "Total", null, report.Total.Hours, report.Total.Revenue,
		report.Total.HourCost, report.Total.DirectOverhead, report.Total.GeneralOverhead, report.Total.TotalCost, report.Total.Margin, report.Total.MarginPercent, []);

	private static string Title(string name, ReportQuery query) => $"{name}: {query.From:dd/MM/yyyy} a {query.To:dd/MM/yyyy}";

	private static ReportFile File(string name, ReportQuery query, ExcelWorkbook book) =>
		new($"{name}-{query.From:yyyyMMdd}-{query.To:yyyyMMdd}.xlsx", ExcelWorkbook.ContentType, book.ToBytes());

	internal static string? StatusText(string? status) => status switch
	{
		RagStatusCodes.Green => "Verde",
		RagStatusCodes.Amber => "Ámbar",
		RagStatusCodes.Red => "Rojo",
		_ => null,
	};

	private static string TrendText(string trend) => trend switch
	{
		"Improving" => "Mejora",
		"Worsening" => "Empeora",
		"Stable" => "Estable",
		"New" => "Primer reporte",
		_ => "Sin reporte",
	};

	private static string DayTypeText(string type) => type switch
	{
		nameof(DayType.Working) => "Hábil",
		nameof(DayType.HalfDay) => "Medio día",
		nameof(DayType.NonWorking) => "No laborable",
		nameof(DayType.Holiday) => "Feriado",
		nameof(DayType.Absence) => "Ausencia",
		_ => "Fuera de vínculo",
	};
}
