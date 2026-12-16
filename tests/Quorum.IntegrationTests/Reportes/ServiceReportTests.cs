using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Quorum.Contracts.Errores;
using Quorum.Contracts.Reportes;
using Quorum.Contracts.Seguridad;
using Quorum.IntegrationTests.Infraestructura;
using Quorum.Model.Clientes;
using Quorum.Model.Sistema;
using Quorum.Services.Sistema;
using Quorum.Testing;

namespace Quorum.IntegrationTests.Reportes;

[Collection(ApiCollection.Name)]
public class ServiceReportTests(ApiFixture fixture)
{
	private readonly QuorumApiFactory _api = fixture.Api;

	private async Task<(Guid ContractId, Guid ManagerPersonId, string ManagerUser)> SeedAsync(bool withContacts = true)
	{
		return await _api.WithDbAsync(async db =>
		{
			var (manager, managerUser) = await TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.GestorDeProyectos);
			var person = await TestData.PersonAsync(db);
			var client = withContacts
				? await ReportsSeed.ClientAsync(db, ("Laura Cliente", $"{TestData.Unique("laura")}@cliente.test", true), ("Pedro Compras", "pedro@cliente.test", false))
				: await ReportsSeed.ClientAsync(db);
			var contract = await ReportsSeed.ContractAsync(db, client.Id, BillingMode.TimeAndMaterials, monthlyHours: 100m);
			var project = await TestData.ProjectAsync(db, manager.Id, person.Id);
			await ReportsSeed.LinkAsync(db, project.Id, client.Id, contract.Id);
			await ReportsSeed.EntryAsync(db, person.Id, project.Id, new DateOnly(2019, 7, 2), 8m);
			await ReportsSeed.EntryAsync(db, person.Id, project.Id, new DateOnly(2019, 7, 10), 12m);
			await ReportsSeed.EntryAsync(db, person.Id, project.Id, new DateOnly(2019, 7, 11), 5m, billable: false);
			return (contract.Id, manager.Id, managerUser.UserName);
		});
	}

	[Fact]
	public async Task The_sheet_shows_contract_against_billable_hours_and_exports()
	{
		var (contractId, _, managerUser) = await SeedAsync();
		var (client, _) = await _api.LoginAsync(managerUser, TestData.DefaultPassword);

		var sheet = (await client.GetFromJsonAsync<ServiceReportDto>($"/api/reportes/service-report?contractId={contractId}&month=2019-07-15"))!;
		Assert.Equal(new DateOnly(2019, 7, 1), sheet.Month);
		Assert.Equal(100m, sheet.ContractedHours);
		Assert.Equal(20m, sheet.Hours);
		Assert.Equal(20m, sheet.ConsumedPercent);
		Assert.Equal(20m, sheet.ProjectedHours); // past month
		Assert.Equal(5, sheet.Weeks.Count);
		Assert.Equal(20m, sheet.Roles.Sum(r => r.Hours));
		Assert.Equal(2, sheet.Contacts.Count);

		var pdf = await client.GetAsync($"/api/reportes/service-report/pdf?contractId={contractId}&month=2019-07-01");
		Assert.Equal(HttpStatusCode.OK, pdf.StatusCode);
		Assert.Equal("application/pdf", pdf.Content.Headers.ContentType!.MediaType);
		Assert.Equal("%PDF", Encoding.ASCII.GetString((await pdf.Content.ReadAsByteArrayAsync())[..4]));

		var excel = await client.GetAsync($"/api/reportes/service-report/excel?contractId={contractId}&month=2019-07-01");
		Assert.Equal(HttpStatusCode.OK, excel.StatusCode);
		Assert.Equal("PK", Encoding.ASCII.GetString((await excel.Content.ReadAsByteArrayAsync())[..2]));
	}

	[Fact]
	public async Task Sending_queues_a_mail_with_the_pdf_and_a_download_link_to_the_contacts()
	{
		var (contractId, _, managerUser) = await SeedAsync();
		var (client, _) = await _api.LoginAsync(managerUser, TestData.DefaultPassword);

		var result = (await (await client.PostAsJsonAsync("/api/reportes/service-report/send", new ServiceReportQuery { ContractId = contractId, Month = new DateOnly(2019, 7, 1) }))
			.Content.ReadFromJsonAsync<ServiceReportSendResultDto>())!;
		var email = Assert.Single(result.Emails);
		Assert.Equal(1, result.Recipients);

		var mail = await _api.WithDbAsync(db => db.Set<MailOutbox>().Include(m => m.Attachments).SingleAsync(m => m.To == email));
		Assert.Equal("reports.serviceReport", mail.Category);
		var attachment = Assert.Single(mail.Attachments);
		Assert.Equal("application/pdf", attachment.ContentType);
		Assert.EndsWith(".pdf", attachment.FileName);
		Assert.Equal("%PDF", Encoding.ASCII.GetString(attachment.Content[..4]));
		await using (var scope = _api.Services.CreateAsyncScope())
			await scope.ServiceProvider.GetRequiredService<IMailOutboxProcessor>().ProcessPendingAsync(500);
		Assert.Contains(_api.Mail.Sent, m => m.To.Any(t => t.Address == email) && m.Attachments.Count == 1);
		var link = Regex.Match(mail.HtmlBody, "href=\"([^\"]+)\"").Groups[1].Value;
		var path = new Uri(WebUtility.HtmlDecode(link)).PathAndQuery;

		var anonymous = _api.Anonymous();
		var download = await anonymous.GetAsync(path);
		Assert.Equal(HttpStatusCode.OK, download.StatusCode);
		Assert.Equal("%PDF", Encoding.ASCII.GetString((await download.Content.ReadAsByteArrayAsync())[..4]));

		var tampered = await anonymous.GetAsync("/api/reportes/service-report/download/no-es-un-token");
		await Problemas.AssertProblemaAsync(tampered, HttpStatusCode.NotFound, ErrorCodes.Reports.InvalidDownloadLink);
	}

	[Fact]
	public async Task Without_recipients_the_sending_fails_with_a_stable_code()
	{
		var (contractId, _, managerUser) = await SeedAsync(withContacts: false);
		var (client, _) = await _api.LoginAsync(managerUser, TestData.DefaultPassword);

		var response = await client.PostAsJsonAsync("/api/reportes/service-report/send", new ServiceReportQuery { ContractId = contractId, Month = new DateOnly(2019, 7, 1) });
		await Problemas.AssertProblemaAsync(response, HttpStatusCode.BadRequest, ErrorCodes.Reports.NoServiceReportContacts);
	}

	[Fact]
	public async Task A_manager_cannot_see_contracts_of_other_projects()
	{
		var (contractId, _, _) = await SeedAsync();
		var (_, other) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.GestorDeProyectos));
		var (client, _) = await _api.LoginAsync(other.UserName, TestData.DefaultPassword);

		var response = await client.GetAsync($"/api/reportes/service-report?contractId={contractId}&month=2019-07-01");
		await Problemas.AssertProblemaAsync(response, HttpStatusCode.Forbidden, ErrorCodes.Reports.ContractNotVisible);
	}
}
