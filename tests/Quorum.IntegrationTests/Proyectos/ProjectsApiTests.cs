using System.Net;
using System.Net.Http.Json;
using Quorum.Contracts.Clientes;
using Quorum.Contracts.Comun;
using Quorum.Contracts.Proyectos;
using Quorum.Contracts.Seguridad;
using Quorum.IntegrationTests.Infraestructura;
using Quorum.Model.Horas;
using Quorum.Model.Personas;
using Quorum.Model.Reportes;
using Quorum.Testing;

namespace Quorum.IntegrationTests.Proyectos;

[Collection(ApiCollection.Name)]
public class ProjectsApiTests(ApiFixture fixture)
{
	private readonly QuorumApiFactory _api = fixture.Api;

	private static SaveProjectRequest NewProject(string? code = null) => new()
	{
		Code = code ?? TestData.Unique("PRJ"),
		Name = TestData.Unique("Proyecto"),
		StartDate = new DateOnly(2025, 1, 1),
		Status = ProjectStatuses.Active,
		Currency = "ARS",
		BudgetHours = 100m,
	};

	private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
	{
		Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
		return (await response.Content.ReadFromJsonAsync<T>())!;
	}

	private async Task<(Person Person, HttpClient Client)> ManagerAsync()
	{
		var (person, user) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.GestorDeProyectos));
		return (person, (await _api.LoginAsync(user.UserName, TestData.DefaultPassword)).Client);
	}

	private async Task<HttpClient> LoginAsAsync(Guid? personId, params string[] roles)
	{
		var user = await _api.WithDbAsync(db => TestData.UserAsync(db, personId: personId, roles: roles));
		return (await _api.LoginAsync(user.UserName, TestData.DefaultPassword)).Client;
	}

	[Fact]
	public async Task The_code_is_unique_and_the_contract_must_belong_to_the_client()
	{
		var admin = await _api.AdminAsync();
		var request = NewProject();
		await ReadAsync<ProjectDto>(await admin.PostAsJsonAsync("/api/proyectos", request));
		var duplicate = NewProject(request.Code.ToLowerInvariant());
		await Problemas.AssertProblemaAsync(await admin.PostAsJsonAsync("/api/proyectos", duplicate), HttpStatusCode.Conflict, "projects.duplicateCode");

		var clientA = await ReadAsync<ClientDto>(await admin.PostAsJsonAsync("/api/clientes", new SaveClientRequest { Name = TestData.Unique("A") }));
		var clientB = await ReadAsync<ClientDto>(await admin.PostAsJsonAsync("/api/clientes", new SaveClientRequest { Name = TestData.Unique("B") }));
		var contract = await ReadAsync<ContractDto>(await admin.PostAsJsonAsync($"/api/clientes/{clientA.Id}/contracts",
			new SaveContractRequest { Name = "T&M", StartDate = new DateOnly(2025, 1, 1), Currency = "ARS" }));
		var mismatch = NewProject();
		mismatch.ClientId = clientB.Id;
		mismatch.ContractId = contract.Id;
		await Problemas.AssertProblemaAsync(await admin.PostAsJsonAsync("/api/proyectos", mismatch), HttpStatusCode.BadRequest, "projects.contractMismatch");
		mismatch.ClientId = clientA.Id;
		var ok = await ReadAsync<ProjectDto>(await admin.PostAsJsonAsync("/api/proyectos", mismatch));
		Assert.Equal("TimeAndMaterials", ok.ContractBillingMode);
	}

	[Fact]
	public async Task A_manager_sees_and_edits_only_their_projects()
	{
		var (manager, client) = await ManagerAsync();
		var (_, other) = await ManagerAsync();

		var created = await ReadAsync<ProjectDto>(await client.PostAsJsonAsync("/api/proyectos", NewProject()));
		Assert.Equal(manager.Id, created.ManagerPersonId);
		Assert.True(created.CanEdit);
		Assert.True(created.CanAssign);

		var mine = (await client.GetFromJsonAsync<PagedResult<ProjectListItemDto>>("/api/proyectos?pageSize=200"))!;
		Assert.Contains(mine.Items, p => p.Id == created.Id);
		var theirs = (await other.GetFromJsonAsync<PagedResult<ProjectListItemDto>>("/api/proyectos?pageSize=200"))!;
		Assert.DoesNotContain(theirs.Items, p => p.Id == created.Id);
		Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync($"/api/proyectos/{created.Id}")).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await other.PutAsJsonAsync($"/api/proyectos/{created.Id}", NewProject())).StatusCode);

		// Finance sees every project (profitability) but does not edit.
		var finance = await LoginAsAsync(null, QuorumPermissions.Roles.Finanzas);
		Assert.Equal(HttpStatusCode.OK, (await finance.GetAsync($"/api/proyectos/{created.Id}")).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await finance.PutAsJsonAsync($"/api/proyectos/{created.Id}", NewProject())).StatusCode);

		// A collaborator without Proyectos.Ver nor Rag.Ver has no projects page.
		var collaborator = await LoginAsAsync(null, QuorumPermissions.Roles.Colaborador);
		Assert.Equal(HttpStatusCode.Forbidden, (await collaborator.GetAsync("/api/proyectos")).StatusCode);
	}

	[Fact]
	public async Task Assignments_belong_to_the_project_manager_and_do_not_overlap()
	{
		var (_, client) = await ManagerAsync();
		var (_, other) = await ManagerAsync();
		var person = await _api.WithDbAsync(db => TestData.PersonAsync(db));
		var project = await ReadAsync<ProjectDto>(await client.PostAsJsonAsync("/api/proyectos", NewProject()));

		var assignment = await ReadAsync<AssignmentDto>(await client.PostAsJsonAsync($"/api/proyectos/{project.Id}/assignments", new SaveAssignmentRequest
		{
			PersonId = person.Id, From = new DateOnly(2025, 1, 1), To = new DateOnly(2025, 6, 30), SoldAllocationPercent = 100, PlannedAllocationPercent = 80, BillRateOverride = 55m,
		}));
		Assert.Equal(person.JobRoleId, assignment.JobRoleId);
		Assert.Equal(55m, assignment.BillRateOverride);

		var overlap = await client.PostAsJsonAsync($"/api/proyectos/{project.Id}/assignments", new SaveAssignmentRequest { PersonId = person.Id, From = new DateOnly(2025, 6, 1) });
		await Problemas.AssertProblemaAsync(overlap, HttpStatusCode.Conflict, "projects.overlappingAssignment");
		Assert.Equal(HttpStatusCode.Forbidden,
			(await other.PostAsJsonAsync($"/api/proyectos/{project.Id}/assignments", new SaveAssignmentRequest { PersonId = person.Id, From = new DateOnly(2025, 7, 1) })).StatusCode);

		var invalid = await client.PostAsJsonAsync($"/api/proyectos/{project.Id}/assignments", new SaveAssignmentRequest { PersonId = person.Id, From = new DateOnly(2025, 7, 1), PlannedAllocationPercent = 120 });
		await Problemas.AssertProblemaAsync(invalid, HttpStatusCode.BadRequest, "general.validacion");

		// The assigned person (a project manager too) now sees the project.
		var assignedUser = await _api.WithDbAsync(db => TestData.UserAsync(db, personId: person.Id, roles: QuorumPermissions.Roles.GestorDeProyectos));
		var assignedClient = (await _api.LoginAsync(assignedUser.UserName, TestData.DefaultPassword)).Client;
		var seen = (await assignedClient.GetFromJsonAsync<ProjectDto>($"/api/proyectos/{project.Id}"))!;
		Assert.False(seen.CanEdit);
	}

	[Fact]
	public async Task Hours_summary_and_rag_chip()
	{
		var admin = await _api.AdminAsync();
		var person = await _api.WithDbAsync(db => TestData.PersonAsync(db));
		var project = await ReadAsync<ProjectDto>(await admin.PostAsJsonAsync("/api/proyectos", NewProject()));
		await _api.WithDbAsync(async db =>
		{
			var sheet = new Timesheet { PersonId = person.Id, WeekStart = new DateOnly(2025, 3, 3) };
			sheet.Entries.Add(new TimeEntry { PersonId = person.Id, ProjectId = project.Id, Date = new DateOnly(2025, 3, 3), Hours = 8m, IsBillable = true });
			sheet.Entries.Add(new TimeEntry { PersonId = person.Id, ProjectId = project.Id, Date = new DateOnly(2025, 3, 4), Hours = 4m, IsBillable = false });
			db.Add(sheet);
			var admins = db.Set<Quorum.Model.Seguridad.User>().First(u => u.UserName == TestSettings.AdminUserName);
			db.Add(new RagReport { ProjectId = project.Id, WeekStart = new DateOnly(2025, 3, 3), ComputedStatus = RagStatus.Amber, OverallStatus = RagStatus.Red, AuthorUserId = admins.Id });
			await db.SaveChangesAsync();
		});

		var summary = (await admin.GetFromJsonAsync<ProjectHoursSummaryDto>($"/api/proyectos/{project.Id}/hours-summary"))!;
		Assert.Equal(12m, summary.LoadedHours);
		Assert.Equal(8m, summary.BillableHours);
		Assert.Equal(12m, summary.ConsumedPercent);
		Assert.Single(summary.ByPerson);

		var list = (await admin.GetFromJsonAsync<PagedResult<ProjectListItemDto>>($"/api/proyectos?search={project.Code}"))!;
		var item = list.Items.Single();
		Assert.Equal("Red", item.LatestRag);
		Assert.Equal(12m, item.LoadedHours);

		await Problemas.AssertProblemaAsync(await admin.DeleteAsync($"/api/proyectos/{project.Id}"), HttpStatusCode.Conflict, "projects.hasTimeEntries");
	}

	[Fact]
	public async Task Team_occupancy_alerts_over_allocation()
	{
		var (manager, client) = await ManagerAsync();
		var person = await _api.WithDbAsync(db => TestData.PersonAsync(db, managerId: manager.Id));
		var stranger = await _api.WithDbAsync(db => TestData.PersonAsync(db));
		foreach (var planned in new[] { 60m, 60m })
		{
			var project = await ReadAsync<ProjectDto>(await client.PostAsJsonAsync("/api/proyectos", NewProject()));
			await ReadAsync<AssignmentDto>(await client.PostAsJsonAsync($"/api/proyectos/{project.Id}/assignments",
				new SaveAssignmentRequest { PersonId = person.Id, From = new DateOnly(2025, 1, 1), PlannedAllocationPercent = planned }));
		}

		var occupancy = (await client.GetFromJsonAsync<TeamOccupancyDto>("/api/proyectos/occupancy?year=2026&month=3"))!;
		var row = occupancy.People.Single(p => p.PersonId == person.Id);
		Assert.True(row.CapacityHours > 0);
		Assert.Equal(Math.Round(row.CapacityHours * 1.2m, 2), row.PlannedHours);
		Assert.True(row.IsOverallocated);
		Assert.Equal(2, row.Projects.Count);
		Assert.DoesNotContain(occupancy.People, p => p.PersonId == stranger.Id);

		var collaborator = await LoginAsAsync(null, QuorumPermissions.Roles.Colaborador);
		Assert.Equal(HttpStatusCode.Forbidden, (await collaborator.GetAsync("/api/proyectos/occupancy?year=2026&month=3")).StatusCode);
	}
}
