using System.Globalization;
using System.Net;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Quorum.Contracts.Errores;
using Quorum.Contracts.Reportes;
using Quorum.Model.Clientes;
using Quorum.Model.Horas;
using Quorum.Model.Sistema;
using Quorum.Services.Reportes.Calculation;
using Quorum.Services.Seguridad;
using Quorum.Services.Sistema;

namespace Quorum.Services.Reportes;

/// <summary>Client weekly service sheet per contract and month: view, PDF, Excel and mailing to the client contacts.</summary>
public interface IServiceReportService
{
	Task<ServiceReportDto> GetAsync(ServiceReportQuery query, CancellationToken cancellationToken = default);
	Task<ReportFile> PdfAsync(ServiceReportQuery query, CancellationToken cancellationToken = default);
	Task<ReportFile> ExcelAsync(ServiceReportQuery query, CancellationToken cancellationToken = default);

	/// <summary>
	/// Mails the sheet to the contacts with ReceivesServiceReport. IMailQueue has no attachments: the mail carries the summary and a signed
	/// download link to the PDF (valid <see cref="ServiceReportService.LinkLifetime"/>) built on <paramref name="publicBaseUrl"/>.
	/// </summary>
	Task<ServiceReportSendResultDto> SendAsync(ServiceReportQuery query, string publicBaseUrl, CancellationToken cancellationToken = default);

	/// <summary>PDF of a signed download link (no session). Throws 404 with <see cref="ErrorCodes.Reports.InvalidDownloadLink"/> if invalid or expired.</summary>
	Task<ReportFile> PdfFromLinkAsync(string token, CancellationToken cancellationToken = default);
}

public sealed class ServiceReportService(
	QuorumDbContext db,
	IReportAccessService accessService,
	IReportDataLoader loader,
	IMailQueue mail,
	IAuditLogger audit,
	IDataProtectionProvider protection,
	TimeProvider clock) : IServiceReportService
{
	public static readonly TimeSpan LinkLifetime = TimeSpan.FromDays(30);
	private const string Purpose = "Quorum.Reportes.ServiceReport";

	private DateOnly Today => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

	public async Task<ServiceReportDto> GetAsync(ServiceReportQuery query, CancellationToken cancellationToken = default)
	{
		await EnsureVisibleAsync(query.ContractId, cancellationToken);
		return await BuildAsync(query.ContractId, query.Month, cancellationToken);
	}

	public async Task<ReportFile> PdfAsync(ServiceReportQuery query, CancellationToken cancellationToken = default)
	{
		var report = await GetAsync(query, cancellationToken);
		return await PdfOfAsync(report, cancellationToken);
	}

	public async Task<ReportFile> ExcelAsync(ServiceReportQuery query, CancellationToken cancellationToken = default)
	{
		var r = await GetAsync(query, cancellationToken);
		var es = CultureInfo.GetCultureInfo("es-AR");
		var summary = new List<(string Label, object? Value)>
		{
			("Cliente", r.ClientName),
			("Contrato", r.ContractName + (r.ContractCode is null ? string.Empty : $" ({r.ContractCode})")),
			("Mes", r.Month.ToString("MMMM yyyy", es)),
			("Horas contratadas", r.ContractedHours),
			("Horas imputadas", r.Hours),
			("Consumido %", r.ConsumedPercent),
			("Horas restantes", r.RemainingHours),
			("Proyección del mes", r.ProjectedHours),
			("Proyección %", r.ProjectedPercent),
			("Días hábiles", r.BusinessDays),
			("Días hábiles transcurridos", r.BusinessDaysElapsed),
		};
		using var book = new ExcelWorkbook()
			.Sheet("Resumen", $"Planilla de servicio · {r.CompanyName}", summary,
				new ExcelColumn<(string Label, object? Value)>("Concepto", x => x.Label),
				new("Valor", x => x.Value, ExcelWorkbook.Hours))
			.Sheet("Avance semanal", r.Weeks,
				new ExcelColumn<ServiceWeekDto>("Semana", w => $"{w.From:dd/MM} al {w.To:dd/MM}"),
				new("Horas", w => w.Hours, ExcelWorkbook.Hours),
				new("Acumulado", w => w.CumulativeHours, ExcelWorkbook.Hours),
				new("Acumulado %", w => w.CumulativePercent, ExcelWorkbook.Percent),
				new("Esperado acumulado", w => w.ExpectedCumulativeHours, ExcelWorkbook.Hours))
			.Sheet("Por rol", r.Roles,
				new ExcelColumn<ServiceRoleDto>("Rol", x => x.Role),
				new("Horas", x => x.Hours, ExcelWorkbook.Hours),
				new("%", x => x.SharePercent, ExcelWorkbook.Percent))
			.Sheet("Por persona", r.People,
				new ExcelColumn<ServicePersonDto>("Persona", x => x.Person),
				new("Rol", x => x.Role),
				new("Horas", x => x.Hours, ExcelWorkbook.Hours))
			.Sheet("Por proyecto", r.Projects,
				new ExcelColumn<ServiceProjectDto>("Código", x => x.Code),
				new("Proyecto", x => x.Name),
				new("Horas", x => x.Hours, ExcelWorkbook.Hours));
		return new ReportFile(FileName(r, "xlsx"), ExcelWorkbook.ContentType, book.ToBytes());
	}

	public async Task<ServiceReportSendResultDto> SendAsync(ServiceReportQuery query, string publicBaseUrl, CancellationToken cancellationToken = default)
	{
		var report = await GetAsync(query, cancellationToken);
		var recipients = report.Contacts.Where(c => c.ReceivesServiceReport && !string.IsNullOrWhiteSpace(c.Email)).ToList();
		if (recipients.Count == 0)
			throw new QuorumException(ErrorCodes.Reports.NoServiceReportContacts, "The client has no contacts that receive the service report.", 400);

		var token = Protector().Protect($"{report.ContractId:N}|{report.Month:yyyy-MM-dd}", LinkLifetime);
		var link = $"{publicBaseUrl.TrimEnd('/')}/api/reportes/service-report/download/{Uri.EscapeDataString(token)}";
		var es = CultureInfo.GetCultureInfo("es-AR");
		var subject = $"Planilla de servicio {report.Month.ToString("MMMM yyyy", es)} · {report.ContractName}";
		var pdf = await PdfOfAsync(report, cancellationToken);
		MailAttachmentData[] attachments = [new(pdf.FileName, pdf.ContentType, pdf.Content)];
		foreach (var contact in recipients)
			await mail.EnqueueAsync(contact.Email!.Trim(), subject, MailBody(report, contact.Name, link, es), "reports.serviceReport", attachments, cancellationToken);
		var emails = recipients.Select(c => c.Email!.Trim()).ToList();
		await audit.LogAsync("reports.serviceReport.send", nameof(Contract), report.ContractId.ToString(), new { Month = report.Month, Recipients = emails }, cancellationToken);
		return new ServiceReportSendResultDto(emails.Count, emails);
	}

	public async Task<ReportFile> PdfFromLinkAsync(string token, CancellationToken cancellationToken = default)
	{
		string payload;
		try
		{
			payload = Protector().Unprotect(token);
		}
		catch (System.Security.Cryptography.CryptographicException)
		{
			throw new NotFoundException("Invalid or expired download link.", ErrorCodes.Reports.InvalidDownloadLink);
		}
		var parts = payload.Split('|');
		if (parts.Length != 2 || !Guid.TryParseExact(parts[0], "N", out var contractId)
			|| !DateOnly.TryParseExact(parts[1], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var month))
			throw new NotFoundException("Invalid or expired download link.", ErrorCodes.Reports.InvalidDownloadLink);
		var report = await BuildAsync(contractId, month, cancellationToken);
		return await PdfOfAsync(report, cancellationToken);
	}

	private ITimeLimitedDataProtector Protector() => protection.CreateProtector(Purpose).ToTimeLimitedDataProtector();

	private async Task EnsureVisibleAsync(Guid contractId, CancellationToken cancellationToken)
	{
		if (!await db.Set<Contract>().AnyAsync(c => c.Id == contractId, cancellationToken))
			throw new NotFoundException();
		var access = await accessService.GetAsync(cancellationToken);
		if (!await access.Contracts(db.Set<Contract>(), db.Set<Model.Proyectos.Project>()).AnyAsync(c => c.Id == contractId, cancellationToken))
			throw new ForbiddenException("The contract is not visible for the user.", ErrorCodes.Reports.ContractNotVisible);
	}

	private async Task<ServiceReportDto> BuildAsync(Guid contractId, DateOnly anyDay, CancellationToken cancellationToken)
	{
		var contract = await db.Set<Contract>().AsNoTracking()
			.Include(c => c.Client).ThenInclude(c => c.Contacts)
			.FirstOrDefaultAsync(c => c.Id == contractId, cancellationToken) ?? throw new NotFoundException();
		var company = await loader.CompanyAsync(cancellationToken);
		var month = ProfitabilityCalculator.MonthStart(anyDay == default ? Today : anyDay);
		var end = ProfitabilityCalculator.MonthEnd(month);

		var raw = await db.Set<TimeEntry>().AsNoTracking()
			.Where(e => e.IsBillable && e.Project.ContractId == contractId && e.Date >= month && e.Date <= end)
			.Select(e => new
			{
				e.Date, e.Hours, e.PersonId, e.ProjectId,
				Person = e.Person.FirstName + " " + e.Person.LastName,
				PersonRole = e.Person.JobRole.Name,
				e.Project.Code, ProjectName = e.Project.Name,
			})
			.ToListAsync(cancellationToken);
		// Role of the hour: the one of the assignment in force (if any), otherwise the person's role.
		var projectIds = raw.Select(r => r.ProjectId).Distinct().ToList();
		var assignments = await db.Set<Model.Proyectos.ProjectAssignment>().AsNoTracking()
			.Where(a => projectIds.Contains(a.ProjectId) && a.JobRoleId != null)
			.Select(a => new { a.ProjectId, a.PersonId, a.From, a.To, Role = a.JobRole!.Name })
			.ToListAsync(cancellationToken);
		var entries = raw.Select(r => new ServiceEntry(r.Date, r.Hours, r.Person,
			assignments.Where(a => a.ProjectId == r.ProjectId && a.PersonId == r.PersonId && a.From <= r.Date && (a.To == null || a.To >= r.Date))
				.OrderByDescending(a => a.From).Select(a => a.Role).FirstOrDefault() ?? r.PersonRole,
			r.Code, r.ProjectName)).ToList();

		var businessDays = CalendarioLaboralCalculo.Calcular(month, end, company.WorkWeek, company.WorkdayHours,
				await db.Set<Model.Ausencias.Holiday>().AsNoTracking().Where(h => h.Date >= month && h.Date <= end && h.Province == null)
					.Select(h => new FeriadoCalendario(h.Date, h.Name, h.Province)).ToListAsync(cancellationToken),
				[])
			.Where(d => d.EsHabil).Select(d => d.Fecha).ToList();
		var sheet = ServiceReportCalculator.Build(month, contract.MonthlyHours, entries, businessDays, Today);

		return new ServiceReportDto
		{
			ContractId = contract.Id,
			ClientName = contract.Client.Name,
			ContractName = contract.Name,
			ContractCode = contract.Code,
			BillingMode = contract.BillingMode.ToString(),
			Month = month,
			CompanyName = company.Name,
			ContractedHours = sheet.ContractedHours,
			Hours = sheet.Hours,
			ConsumedPercent = sheet.ConsumedPercent,
			RemainingHours = sheet.RemainingHours,
			ProjectedHours = sheet.ProjectedHours,
			ProjectedPercent = sheet.ProjectedPercent,
			BusinessDays = sheet.BusinessDays,
			BusinessDaysElapsed = sheet.BusinessDaysElapsed,
			Weeks = sheet.Weeks.Select(w => new ServiceWeekDto(w.WeekStart, w.From, w.To, w.Hours, w.CumulativeHours, w.CumulativePercent, w.ExpectedCumulativeHours)).ToList(),
			Roles = sheet.Roles.Select(r => new ServiceRoleDto(r.Role, r.Hours, r.SharePercent)).ToList(),
			People = sheet.People.Select(p => new ServicePersonDto(p.Person, p.Role, p.Hours)).ToList(),
			Projects = sheet.Projects.Select(p => new ServiceProjectDto(p.Code, p.Name, p.Hours)).ToList(),
			Contacts = contract.Client.Contacts.OrderBy(c => c.Name).Select(c => new ServiceContactDto(c.Name, c.Email, c.Role, c.ReceivesServiceReport)).ToList(),
		};
	}

	private async Task<ReportFile> PdfOfAsync(ServiceReportDto report, CancellationToken cancellationToken)
	{
		var company = await loader.CompanyAsync(cancellationToken);
		byte[]? logo = null;
		if (company.LogoFileId is { } logoId)
			logo = await db.Set<StoredFile>().AsNoTracking().Where(f => f.Id == logoId).Select(f => f.Content).FirstOrDefaultAsync(cancellationToken);
		return new ReportFile(FileName(report, "pdf"), "application/pdf", ServiceReportPdf.Render(report, logo, clock.GetUtcNow()));
	}

	private static string FileName(ServiceReportDto report, string extension)
	{
		var name = new string((report.ContractCode ?? report.ContractName).Select(c => char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : '-').ToArray()).Trim('-');
		return $"planilla-{name}-{report.Month:yyyy-MM}.{extension}";
	}

	private static string MailBody(ServiceReportDto r, string contactName, string link, CultureInfo es)
	{
		static string H(string? text) => WebUtility.HtmlEncode(text ?? string.Empty);
		string Num(decimal? value) => value is { } v ? v.ToString("N2", es) : "-";
		var sb = new StringBuilder();
		sb.Append("<p>Hola ").Append(H(contactName)).Append(",</p>");
		sb.Append("<p>Te enviamos la planilla de servicio de <strong>").Append(H(r.ContractName)).Append("</strong> correspondiente a ")
			.Append(H(r.Month.ToString("MMMM yyyy", es))).Append(".</p>");
		sb.Append("<table style=\"border-collapse:collapse;font-family:Arial,sans-serif;font-size:14px\">");
		Row("Horas contratadas", Num(r.ContractedHours));
		Row("Horas imputadas", Num(r.Hours));
		Row("Consumido", r.ConsumedPercent is { } p ? p.ToString("N1", es) + " %" : "-");
		Row("Proyección del mes", Num(r.ProjectedHours));
		sb.Append("</table>");
		sb.Append("<p><a href=\"").Append(H(link)).Append("\">Descargar la planilla en PDF</a> (el enlace vence en ")
			.Append((int)LinkLifetime.TotalDays).Append(" días).</p>");
		sb.Append("<p>Saludos,<br/>").Append(H(r.CompanyName)).Append("</p>");
		return sb.ToString();

		void Row(string label, string value) =>
			sb.Append("<tr><td style=\"padding:4px 12px 4px 0;color:#6b7280\">").Append(H(label)).Append("</td><td style=\"padding:4px 0;font-weight:600\">")
				.Append(H(value)).Append("</td></tr>");
	}
}
