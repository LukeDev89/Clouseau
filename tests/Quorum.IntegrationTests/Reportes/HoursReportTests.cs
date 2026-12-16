using System.Net;
using System.Net.Http.Json;
using Quorum.Contracts.Reportes;
using Quorum.Contracts.Seguridad;
using Quorum.IntegrationTests.Infraestructura;
using Quorum.Model.Clientes;
using Quorum.Testing;

namespace Quorum.IntegrationTests.Reportes;

[Collection(ApiCollection.Name)]
public class HoursReportTests(ApiFixture fixture)
{
	private readonly QuorumApiFactory _api = fixture.Api;

	[Fact]
	public async Task A_manager_only_sees_their_projects_and_people()
	{
		var (gestor, gestorUser) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.GestorDeProyectos));
		var (own, other) = await _api.WithDbAsync(async db =>
		{
			var member = await TestData.PersonAsync(db);
			var stranger = await TestData.PersonAsync(db);
			var own = await TestData.ProjectAsync(db, gestor.Id, member.Id);
			var other = await TestData.ProjectAsync(db, null, stranger.Id);
			await ReportsSeed.EntryAsync(db, member.Id, own.Id, new DateOnly(2019, 5, 6), 5m);
			await ReportsSeed.EntryAsync(db, stranger.Id, other.Id, new DateOnly(2019, 5, 7), 7m);
			return (own, other);
		});

		var (client, _) = await _api.LoginAsync(gestorUser.UserName, TestData.DefaultPassword);
		var report = (await client.GetFromJsonAsync<HoursReportDto>("/api/reportes/hours?from=2019-05-01&to=2019-05-31&groupBy=Project"))!;
		Assert.Contains(report.Rows, r => r.Id == own.Id && r.Hours == 5m);
		Assert.DoesNotContain(report.Rows, r => r.Id == other.Id);

		var filters = (await client.GetFromJsonAsync<ReportFiltersDto>("/api/reportes/filters"))!;
		Assert.Contains(filters.Projects, p => p.Id == own.Id);
		Assert.DoesNotContain(filters.Projects, p => p.Id == other.Id);

		var admin = await _api.AdminAsync();
		var all = (await admin.GetFromJsonAsync<HoursReportDto>("/api/reportes/hours?from=2019-05-01&to=2019-05-31&groupBy=ProjectPerson"))!;
		Assert.Contains(all.Rows, r => r.Id == own.Id);
		Assert.Contains(all.Rows, r => r.Id == other.Id && r.Hours == 7m && r.SecondaryLabel != null);

		var excel = await client.GetAsync("/api/reportes/hours/excel?from=2019-05-01&to=2019-05-31");
		Assert.Equal(HttpStatusCode.OK, excel.StatusCode);
		Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", excel.Content.Headers.ContentType!.MediaType);
	}

	[Fact]
	public async Task A_collaborator_cannot_see_reports()
	{
		var (_, user) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db));
		var (client, _) = await _api.LoginAsync(user.UserName, TestData.DefaultPassword);

		Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/reportes/hours?from=2019-05-01&to=2019-05-31")).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/reportes/filters")).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/reportes/rag/portfolio")).StatusCode);
	}

	[Fact]
	public async Task Occupancy_and_overtime_of_a_person()
	{
		var person = await _api.WithDbAsync(async db =>
		{
			var person = await TestData.PersonAsync(db, hireDate: new DateOnly(2015, 1, 1));
			var project = await TestData.ProjectAsync(db, null, person.Id);
			await ReportsSeed.EntryAsync(db, person.Id, project.Id, new DateOnly(2019, 6, 3), 10m); // Monday: +2
			await ReportsSeed.EntryAsync(db, person.Id, project.Id, new DateOnly(2019, 6, 4), 8m, billable: false);
			await ReportsSeed.EntryAsync(db, person.Id, project.Id, new DateOnly(2019, 6, 8), 3m); // Saturday: +3
			return person;
		});
		var admin = await _api.AdminAsync();

		var occupancy = (await admin.GetFromJsonAsync<OccupancyReportDto>($"/api/reportes/occupancy?from=2019-06-01&to=2019-06-30&personId={person.Id}"))!;
		var row = Assert.Single(occupancy.Rows);
		Assert.Equal(21m, row.Hours);
		Assert.Equal(13m, row.BillableHours);
		Assert.True(row.CapacityHours > 0);
		Assert.Equal(Math.Round(13m / row.CapacityHours * 100m, 2, MidpointRounding.AwayFromZero), row.OccupancyPercent);

		var overtime = (await admin.GetFromJsonAsync<OvertimeReportDto>($"/api/reportes/overtime?from=2019-06-01&to=2019-06-30&personId={person.Id}"))!;
		var extra = Assert.Single(overtime.Rows);
		Assert.Equal(2m, extra.WorkingDayExcess);
		Assert.Equal(3m, extra.NonWorkingDayHours);
		Assert.Equal(5m, extra.TotalOvertime);
		Assert.Equal(2, extra.Days.Count);
	}

	[Fact]
	public async Task Contract_consumption_of_the_month()
	{
		var contract = await _api.WithDbAsync(async db =>
		{
			var person = await TestData.PersonAsync(db);
			var client = await ReportsSeed.ClientAsync(db);
			var contract = await ReportsSeed.ContractAsync(db, client.Id, BillingMode.Retainer, monthlyHours: 100m, monthlyFee: 1000m);
			var project = await TestData.ProjectAsync(db, null, person.Id);
			await ReportsSeed.LinkAsync(db, project.Id, client.Id, contract.Id);
			await ReportsSeed.EntryAsync(db, person.Id, project.Id, new DateOnly(2019, 8, 5), 30m);
			await ReportsSeed.EntryAsync(db, person.Id, project.Id, new DateOnly(2019, 8, 6), 10m, billable: false);
			await ReportsSeed.EntryAsync(db, person.Id, project.Id, new DateOnly(2019, 7, 6), 12m);
			return contract;
		});
		var admin = await _api.AdminAsync();

		var report = (await admin.GetFromJsonAsync<ContractConsumptionReportDto>($"/api/reportes/contract-consumption?from=2019-08-01&to=2019-08-31&contractId={contract.Id}"))!;
		var row = Assert.Single(report.Rows);
		Assert.Equal(30m, row.Hours);
		Assert.Equal(30m, row.ConsumedPercent);
		Assert.Equal(100m, row.MonthElapsedPercent); // a past month is complete
		Assert.Equal(-70m, row.DeviationPoints);
		Assert.Equal("Green", row.Status);
		Assert.Equal(42m, row.AccumulatedHours);
	}
}
