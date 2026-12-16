using System.Net;
using System.Net.Http.Json;
using Quorum.Contracts.Comun;
using Quorum.Contracts.Errores;
using Quorum.Contracts.Reportes;
using Quorum.Contracts.Seguridad;
using Quorum.IntegrationTests.Infraestructura;
using Quorum.Model.Clientes;
using Quorum.Testing;

namespace Quorum.IntegrationTests.Reportes;

[Collection(ApiCollection.Name)]
public class ProfitabilityReportTests(ApiFixture fixture)
{
	private readonly QuorumApiFactory _api = fixture.Api;

	/// <summary>Same worked example as the unit test, in March 2019 (a month no other test uses: the general overhead is spread over every hour).</summary>
	[Fact]
	public async Task Profitability_and_costs_follow_the_worked_example()
	{
		var march = new DateOnly(2019, 3, 1);
		var (a, b, p1, p2) = await _api.WithDbAsync(async db =>
		{
			var senior = await ReportsSeed.SeniorityAsync(db);
			var p1 = await TestData.PersonAsync(db);
			var p2 = await TestData.PersonAsync(db);
			await ReportsSeed.SetSeniorityAsync(db, p1.Id, senior.Id);
			var client = await ReportsSeed.ClientAsync(db);
			var contract = await ReportsSeed.ContractAsync(db, client.Id, BillingMode.TimeAndMaterials, "USD",
				rates: [(p1.JobRoleId, senior.Id, 50m), (p1.JobRoleId, null, 40m)]);
			var a = await TestData.ProjectAsync(db, null, p1.Id, p2.Id);
			var b = await TestData.ProjectAsync(db, null, p1.Id);
			await ReportsSeed.LinkAsync(db, a.Id, client.Id, contract.Id);
			await ReportsSeed.LinkAsync(db, b.Id, null, null, internalProject: true);
			await ReportsSeed.RateAsync(db, march, "USD", 1000m);
			await ReportsSeed.CostAsync(db, p1.Id, 800_000m);
			await ReportsSeed.CostAsync(db, p2.Id, 480_000m);
			await ReportsSeed.EntryAsync(db, p1.Id, a.Id, new DateOnly(2019, 3, 4), 10m);
			await ReportsSeed.EntryAsync(db, p2.Id, a.Id, new DateOnly(2019, 3, 5), 5m);
			await ReportsSeed.EntryAsync(db, p2.Id, a.Id, new DateOnly(2019, 3, 5), 2m, billable: false);
			await ReportsSeed.EntryAsync(db, p1.Id, b.Id, new DateOnly(2019, 3, 6), 3m, billable: false);
			await ReportsSeed.OverheadAsync(db, march, 10_000m, a.Id);
			await ReportsSeed.OverheadAsync(db, march, 30_000m);
			return (a, b, p1, p2);
		});
		var (_, finanzas) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.Finanzas));
		var (client, _) = await _api.LoginAsync(finanzas.UserName, TestData.DefaultPassword);

		var report = (await client.GetFromJsonAsync<ProfitabilityReportDto>("/api/reportes/profitability?from=2019-03-01&to=2019-03-31"))!;
		var rowA = Assert.Single(report.Rows, r => r.Id == a.Id);
		Assert.Equal(700_000m, rowA.Revenue);
		Assert.Equal(71_000m, rowA.HourCost);
		Assert.Equal(10_000m, rowA.DirectOverhead);
		Assert.Equal(25_500m, rowA.GeneralOverhead);
		Assert.Equal(593_500m, rowA.Margin);
		Assert.Equal(84.79m, rowA.MarginPercent);
		var rowB = Assert.Single(report.Rows, r => r.Id == b.Id);
		Assert.Equal(-19_500m, rowB.Margin);
		Assert.Equal(574_000m, report.Total.Margin);
		Assert.Equal("ARS", report.Currency);

		var byClient = (await client.GetFromJsonAsync<ProfitabilityReportDto>("/api/reportes/profitability?from=2019-03-01&to=2019-03-31&groupBy=Client&projectId=" + a.Id))!;
		Assert.Equal(700_000m, Assert.Single(byClient.Rows).Revenue);

		var costs = (await client.GetFromJsonAsync<CostReportDto>($"/api/reportes/costs?from=2019-03-01&to=2019-03-31&projectId={a.Id}"))!;
		Assert.Equal(50_000m, costs.Rows.Single(r => r.PersonId == p1.Id).Cost);
		Assert.Equal(5_000m, costs.Rows.Single(r => r.PersonId == p1.Id).AverageHourCost);
		Assert.Equal(21_000m, costs.Rows.Single(r => r.PersonId == p2.Id).Cost);
		Assert.Equal(10_000m, costs.DirectOverhead);

		var excel = await client.GetAsync("/api/reportes/profitability/excel?from=2019-03-01&to=2019-03-31");
		Assert.Equal(HttpStatusCode.OK, excel.StatusCode);
		Assert.Equal("PK", System.Text.Encoding.ASCII.GetString((await excel.Content.ReadAsByteArrayAsync())[..2]));
	}

	[Fact]
	public async Task A_manager_without_cost_permissions_gets_403()
	{
		var (_, gestor) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.GestorDeProyectos));
		var (client, _) = await _api.LoginAsync(gestor.UserName, TestData.DefaultPassword);

		Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/reportes/profitability?from=2019-03-01&to=2019-03-31")).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/reportes/costs?from=2019-03-01&to=2019-03-31")).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/reportes/overhead")).StatusCode);
	}

	[Fact]
	public async Task An_invalid_range_is_rejected_with_a_stable_code()
	{
		var admin = await _api.AdminAsync();
		var response = await admin.GetAsync("/api/reportes/profitability?from=2019-05-01&to=2019-03-31");
		await Problemas.AssertProblemaAsync(response, HttpStatusCode.BadRequest, ErrorCodes.Reports.InvalidRange);
	}

	[Fact]
	public async Task Overhead_costs_crud_with_validation()
	{
		var (_, finanzas) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.Finanzas));
		var (client, _) = await _api.LoginAsync(finanzas.UserName, TestData.DefaultPassword);
		var category = TestData.Unique("Alquiler");

		var invalid = await client.PostAsJsonAsync("/api/reportes/overhead", new SaveOverheadCostRequest { Month = new DateOnly(2019, 4, 1), Category = category, Amount = 0m });
		await Problemas.AssertProblemaAsync(invalid, HttpStatusCode.BadRequest, ErrorCodes.Validacion);

		var created = await (await client.PostAsJsonAsync("/api/reportes/overhead",
			new SaveOverheadCostRequest { Month = new DateOnly(2019, 4, 17), Category = category, Amount = 1500m, Currency = "usd" }))
			.Content.ReadFromJsonAsync<OverheadCostDto>();
		Assert.Equal(new DateOnly(2019, 4, 1), created!.Month);
		Assert.Equal("USD", created.Currency);
		Assert.Null(created.ProjectId);

		var updated = await (await client.PutAsJsonAsync($"/api/reportes/overhead/{created.Id}",
			new SaveOverheadCostRequest { Month = new DateOnly(2019, 4, 1), Category = category, Amount = 2000m, Currency = "ARS" }))
			.Content.ReadFromJsonAsync<OverheadCostDto>();
		Assert.Equal(2000m, updated!.Amount);

		var page = await client.GetFromJsonAsync<PagedResult<OverheadCostDto>>($"/api/reportes/overhead?search={category}&general=true");
		Assert.Single(page!.Items);

		Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/reportes/overhead/{created.Id}")).StatusCode);
		page = await client.GetFromJsonAsync<PagedResult<OverheadCostDto>>($"/api/reportes/overhead?search={category}");
		Assert.Empty(page!.Items);
	}
}
