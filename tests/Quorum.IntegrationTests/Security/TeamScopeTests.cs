using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Quorum.Contracts.Absences;
using Quorum.Contracts.Boards;
using Quorum.Contracts.Clients;
using Quorum.Contracts.Common;
using Quorum.Contracts.Errors;
using Quorum.Contracts.People;
using Quorum.Contracts.Projects;
using Quorum.Contracts.Reports;
using Quorum.Contracts.Security;
using Quorum.IntegrationTests.Infrastructure;
using Quorum.Model.Boards;
using Quorum.Model.Clients;
using Quorum.Model.People;
using Quorum.Model.Projects;
using Quorum.Model.Security;
using Quorum.Testing;

namespace Quorum.IntegrationTests.Security;

/// <summary>
/// Team scope: people, teams, projects, clients, hours, absences, reports, RAG and board connections are limited to the teams of the user;
/// what is out of scope does not exist (404 or absent from lists). Management, HR and Finance widen it by area; the administrator sees everything.
/// </summary>
[Collection(ApiCollection.Name)]
public class TeamScopeTests(ApiFixture fixture)
{
	private const string Week = "2026-11-02";
	private readonly QuorumApiFactory _api = fixture.Api;

	/// <summary>
	/// Three teams: A (lead LeadA, members Shared and MateA), B (lead LeadB, members Shared and MateB) and C (lead LeadC, member MateC).
	/// One project per team; the clients of A and C; a board connection per team.
	/// </summary>
	private sealed record World(
		Person Shared, User SharedUser, Person LeadA, User LeadAUser, Person MateA, Person LeadB, Person MateB, Person LeadC, User LeadCUser, Person MateC,
		Team A, Team B, Team C, Project ProjectA, Project ProjectB, Project ProjectC, Client ClientA, Client ClientC,
		Guid ConnectionA, Guid ConnectionB, Guid ConnectionC);

	private async Task<World> WorldAsync()
	{
		var (shared, sharedUser) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db));
		var (leadA, leadAUser) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.ProjectManager));
		var (leadB, _) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.ProjectManager));
		var (leadC, leadCUser) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.ProjectManager));
		var mateA = await _api.WithDbAsync(db => TestData.PersonAsync(db));
		var mateB = await _api.WithDbAsync(db => TestData.PersonAsync(db));
		var mateC = await _api.WithDbAsync(db => TestData.PersonAsync(db));
		var a = await _api.WithDbAsync(db => TestData.TeamAsync(db, leadA.Id, shared.Id, mateA.Id));
		var b = await _api.WithDbAsync(db => TestData.TeamAsync(db, leadB.Id, shared.Id, mateB.Id));
		var c = await _api.WithDbAsync(db => TestData.TeamAsync(db, leadC.Id, mateC.Id));
		var projectA = await _api.WithDbAsync(db => TestData.TeamProjectAsync(db, a.Id));
		var projectB = await _api.WithDbAsync(db => TestData.TeamProjectAsync(db, b.Id));
		var projectC = await _api.WithDbAsync(db => TestData.TeamProjectAsync(db, c.Id));
		var (clientA, clientC) = await _api.WithDbAsync(async db =>
		{
			var first = new Client { Name = TestData.Unique("Cliente A") };
			var third = new Client { Name = TestData.Unique("Cliente C") };
			db.AddRange(first, third);
			(await db.Set<Project>().SingleAsync(p => p.Id == projectA.Id)).ClientId = first.Id;
			(await db.Set<Project>().SingleAsync(p => p.Id == projectC.Id)).ClientId = third.Id;
			await db.SaveChangesAsync();
			return (first, third);
		});
		var connections = await _api.WithDbAsync(async db =>
		{
			var list = new[] { a, b, c }.Select(t => new BoardConnection
			{
				TeamId = t.Id, Name = TestData.Unique("Tablero"), Provider = BoardProvider.AzureDevOps, BaseUrl = "https://dev.azure.com/" + TestData.Unique("org"),
			}).ToList();
			db.AddRange(list);
			await db.SaveChangesAsync();
			return list.Select(x => x.Id).ToList();
		});
		return new World(shared, sharedUser, leadA, leadAUser, mateA, leadB, mateB, leadC, leadCUser, mateC, a, b, c, projectA, projectB, projectC, clientA, clientC,
			connections[0], connections[1], connections[2]);
	}

	private async Task<HttpClient> LoginAsync(User user) => (await _api.LoginAsync(user.UserName, TestData.DefaultPassword)).Client;

	private async Task<HttpClient> LoginAsAsync(params string[] roles)
	{
		var (_, user) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: roles));
		return await LoginAsync(user);
	}

	private static Task<IReadOnlyList<Guid>> PeopleAsync(HttpClient client) =>
		AllPagesAsync<PersonListItemDto>(client, "/api/people", p => p.Id);

	private static Task<IReadOnlyList<Guid>> ProjectsAsync(HttpClient client) =>
		AllPagesAsync<ProjectListItemDto>(client, "/api/projects", p => p.Id);

	/// <summary>Every page of a list (the shared database of the suite can hold more rows than the maximum page size).</summary>
	private static async Task<IReadOnlyList<Guid>> AllPagesAsync<T>(HttpClient client, string path, Func<T, Guid> id)
	{
		var ids = new List<Guid>();
		for (var page = 1; ; page++)
		{
			var result = (await client.GetFromJsonAsync<PagedResult<T>>($"{path}?page={page}&pageSize={PageQuery.MaxPageSize}"))!;
			ids.AddRange(result.Items.Select(id));
			if (page >= result.TotalPages)
				return ids;
		}
	}

	private static async Task<IReadOnlyList<Guid>> TeamsAsync(HttpClient client) =>
		(await client.GetFromJsonAsync<List<TeamListItemDto>>("/api/people/teams"))!.Select(t => t.Id).ToList();

	private static async Task<IReadOnlyList<Guid>> LookupAsync(HttpClient client, string kind, string search) =>
		(await client.GetFromJsonAsync<List<LookupItem>>($"/api/lookups/{kind}?take=200&search={Uri.EscapeDataString(search)}"))!.Select(i => i.Id).ToList();

	private static async Task<IReadOnlyList<Guid>> ConnectionsAsync(HttpClient client) =>
		(await client.GetFromJsonAsync<List<BoardConnectionDto>>("/api/boards/connections"))!.Select(c => c.Id).ToList();

	private static async Task<HttpStatusCode> StatusAsync(Task<HttpResponseMessage> request) => (await request).StatusCode;

	[Fact]
	public async Task A_member_of_two_teams_only_sees_those_teams_their_people_and_their_projects()
	{
		var w = await WorldAsync();
		var client = await LoginAsync(w.SharedUser);

		var people = await PeopleAsync(client);
		Assert.Contains(w.Shared.Id, people);
		Assert.Contains(w.MateA.Id, people);
		Assert.Contains(w.MateB.Id, people);
		Assert.DoesNotContain(w.MateC.Id, people);
		Assert.DoesNotContain(w.LeadC.Id, people);
		Assert.Equal(HttpStatusCode.OK, await StatusAsync(client.GetAsync($"/api/people/{w.MateB.Id}")));
		Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(client.GetAsync($"/api/people/{w.MateC.Id}")));
		Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(client.GetAsync($"/api/people/{w.MateC.Id}/assignments")));
		Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(client.GetAsync($"/api/people/{w.MateC.Id}/avatar")));

		var teams = await TeamsAsync(client);
		Assert.Contains(w.A.Id, teams);
		Assert.Contains(w.B.Id, teams);
		Assert.DoesNotContain(w.C.Id, teams);
		Assert.Equal(HttpStatusCode.OK, await StatusAsync(client.GetAsync($"/api/people/teams/{w.B.Id}")));
		Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(client.GetAsync($"/api/people/teams/{w.C.Id}")));

		var projects = await ProjectsAsync(client);
		Assert.Contains(w.ProjectA.Id, projects);
		Assert.Contains(w.ProjectB.Id, projects);
		Assert.DoesNotContain(w.ProjectC.Id, projects);
		var projectA = (await client.GetFromJsonAsync<ProjectDto>($"/api/projects/{w.ProjectA.Id}"))!;
		Assert.False(projectA.CanEdit);
		Assert.Equal(w.A.Id, projectA.TeamId);
		Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(client.GetAsync($"/api/projects/{w.ProjectC.Id}")));
		Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(client.GetAsync($"/api/projects/{w.ProjectC.Id}/assignments")));
		Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(client.GetAsync($"/api/projects/{w.ProjectC.Id}/hours-summary")));

		// Pickers follow the same scope.
		Assert.Contains(w.MateB.Id, await LookupAsync(client, "people", ""));
		Assert.DoesNotContain(w.MateC.Id, await LookupAsync(client, "people", ""));
		Assert.Contains(w.ProjectB.Id, await LookupAsync(client, "projects", ""));
		Assert.DoesNotContain(w.ProjectC.Id, await LookupAsync(client, "projects", ""));

		// The team calendar of absences: the people of their teams, not the others.
		var calendar = (await client.GetFromJsonAsync<TeamCalendarDto>("/api/absences/calendar?year=2026&month=11"))!;
		Assert.Contains(calendar.People, p => p.PersonId == w.MateB.Id);
		Assert.DoesNotContain(calendar.People, p => p.PersonId == w.MateC.Id);
		Assert.Contains(calendar.Teams, t => t.Id == w.A.Id);
		Assert.DoesNotContain(calendar.Teams, t => t.Id == w.C.Id);

		// Seeing their mates does not let them act on them: hours, feedback history and equipment of others do not exist for them.
		Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(client.GetAsync($"/api/hours/week?weekStart={Week}&personId={w.MateA.Id}")));
		Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(client.GetAsync($"/api/feedback/people/{w.MateC.Id}/history")));
		Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(client.GetAsync($"/api/inventory/people/{w.MateC.Id}/equipment")));

		// No board configuration nor clients for a collaborator.
		Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(client.GetAsync("/api/boards/connections")));
		Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(client.GetAsync("/api/clients")));
	}

	[Fact]
	public async Task A_lead_manages_their_team_projects_and_people_and_nothing_of_other_teams()
	{
		var w = await WorldAsync();
		var client = await LoginAsync(w.LeadAUser);

		var people = await PeopleAsync(client);
		Assert.Contains(w.Shared.Id, people);
		Assert.Contains(w.MateA.Id, people);
		Assert.DoesNotContain(w.MateB.Id, people);
		Assert.DoesNotContain(w.MateC.Id, people);
		Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(client.GetAsync($"/api/people/{w.MateB.Id}")));

		Assert.Equal([w.A.Id], (await TeamsAsync(client)).Where(id => id == w.A.Id || id == w.B.Id || id == w.C.Id));
		Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(client.GetAsync($"/api/people/teams/{w.B.Id}")));

		// The projects of the team they lead are theirs to edit and staff; the rest do not exist.
		var projectA = (await client.GetFromJsonAsync<ProjectDto>($"/api/projects/{w.ProjectA.Id}"))!;
		Assert.True(projectA.CanEdit);
		Assert.True(projectA.CanAssign);
		Assert.Contains(w.ProjectA.Id, await ProjectsAsync(client));
		Assert.DoesNotContain(w.ProjectB.Id, await ProjectsAsync(client));
		Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(client.GetAsync($"/api/projects/{w.ProjectB.Id}")));
		Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(client.PostAsJsonAsync($"/api/projects/{w.ProjectB.Id}/assignments",
			new SaveAssignmentRequest { PersonId = w.MateA.Id, From = new DateOnly(2026, 1, 1) })));
		var assigned = await client.PostAsJsonAsync($"/api/projects/{w.ProjectA.Id}/assignments", new SaveAssignmentRequest { PersonId = w.MateA.Id, From = new DateOnly(2026, 1, 1) });
		Assert.True(assigned.IsSuccessStatusCode, await assigned.Content.ReadAsStringAsync());
		Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(client.PostAsJsonAsync($"/api/projects/{w.ProjectA.Id}/assignments",
			new SaveAssignmentRequest { PersonId = w.MateC.Id, From = new DateOnly(2026, 1, 1) })));
		// A new project can only be given to a team they see.
		var foreignTeam = await client.PostAsJsonAsync("/api/projects", new SaveProjectRequest
		{
			Code = TestData.Unique("P").ToUpperInvariant(), Name = TestData.Unique("Proyecto"), StartDate = new DateOnly(2026, 1, 1), TeamId = w.C.Id,
		});
		Assert.Equal(HttpStatusCode.NotFound, foreignTeam.StatusCode);

		// Hours: the week of their people is readable; the one of another team does not exist.
		Assert.Equal(HttpStatusCode.OK, await StatusAsync(client.GetAsync($"/api/hours/week?weekStart={Week}&personId={w.MateA.Id}")));
		Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(client.GetAsync($"/api/hours/week?weekStart={Week}&personId={w.MateB.Id}")));

		// RAG: their team project yes, the others no.
		Assert.Equal(HttpStatusCode.OK, await StatusAsync(client.PutAsJsonAsync($"/api/reports/rag/projects/{w.ProjectA.Id}/weeks/{Week}", new SaveRagReportRequest { Summary = "Bien." })));
		await Problems.AssertProblemAsync(await client.GetAsync($"/api/reports/rag/projects/{w.ProjectC.Id}/weeks/{Week}"), HttpStatusCode.NotFound, ErrorCodes.Reports.ProjectNotVisible);
		Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(client.PutAsJsonAsync($"/api/reports/rag/projects/{w.ProjectC.Id}/weeks/{Week}", new SaveRagReportRequest())));
		var portfolio = (await client.GetFromJsonAsync<RagPortfolioDto>($"/api/reports/rag/portfolio"))!;
		Assert.Contains(portfolio.Items, i => i.ProjectId == w.ProjectA.Id);
		Assert.DoesNotContain(portfolio.Items, i => i.ProjectId == w.ProjectC.Id);

		// Reports: only their projects are offered.
		var filters = (await client.GetFromJsonAsync<ReportFiltersDto>("/api/reports/filters"))!;
		Assert.Contains(filters.Projects, p => p.Id == w.ProjectA.Id);
		Assert.DoesNotContain(filters.Projects, p => p.Id == w.ProjectC.Id);

		// Clients: the ones of their projects.
		var clients = (await client.GetFromJsonAsync<PagedResult<ClientListItemDto>>("/api/clients?pageSize=500"))!;
		Assert.Contains(clients.Items, c => c.Id == w.ClientA.Id);
		Assert.DoesNotContain(clients.Items, c => c.Id == w.ClientC.Id);
		Assert.Equal(HttpStatusCode.OK, await StatusAsync(client.GetAsync($"/api/clients/{w.ClientA.Id}")));
		Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(client.GetAsync($"/api/clients/{w.ClientC.Id}")));
		Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(client.GetAsync($"/api/clients/{w.ClientC.Id}/contracts/lookup")));

		// Internal tasks: of their team project yes, of another team no.
		Assert.Equal(HttpStatusCode.OK, await StatusAsync(client.GetAsync($"/api/boards/projects/{w.ProjectA.Id}/internal-tasks")));
		Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(client.GetAsync($"/api/boards/projects/{w.ProjectC.Id}/internal-tasks")));
	}

	[Fact]
	public async Task Each_team_has_its_own_board_connections_and_only_its_lead_configures_them()
	{
		var w = await WorldAsync();
		var lead = await LoginAsync(w.LeadAUser);

		var connections = (await lead.GetFromJsonAsync<List<BoardConnectionDto>>("/api/boards/connections"))!;
		var own = Assert.Single(connections, c => c.Id == w.ConnectionA);
		Assert.True(own.CanManage);
		Assert.Equal(w.A.Id, own.TeamId);
		Assert.DoesNotContain(connections, c => c.Id == w.ConnectionB || c.Id == w.ConnectionC);

		// Own connection: edit, links and runs. Another team's: it does not exist.
		var update = new SaveBoardConnectionRequest
		{
			TeamId = w.A.Id, Name = TestData.Unique("Tablero A"), Provider = BoardProviders.AzureDevOps, BaseUrl = "https://dev.azure.com/" + TestData.Unique("org"), Token = "pat",
		};
		var updated = await lead.PutAsJsonAsync($"/api/boards/connections/{w.ConnectionA}", update);
		Assert.True(updated.IsSuccessStatusCode, await updated.Content.ReadAsStringAsync());
		Assert.Equal(HttpStatusCode.OK, await StatusAsync(lead.GetAsync($"/api/boards/connections/{w.ConnectionA}/runs")));
		update.TeamId = w.C.Id;
		Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(lead.PutAsJsonAsync($"/api/boards/connections/{w.ConnectionC}", update)));
		Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(lead.DeleteAsync($"/api/boards/connections/{w.ConnectionC}")));
		Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(lead.PostAsync($"/api/boards/connections/{w.ConnectionC}/sync", null)));
		Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(lead.GetAsync($"/api/boards/connections/{w.ConnectionC}/runs")));
		Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(lead.GetAsync($"/api/boards/connections/{w.ConnectionC}/links")));

		// Moving their connection to another team, or creating one there, is not possible either.
		Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(lead.PutAsJsonAsync($"/api/boards/connections/{w.ConnectionA}", update)));
		Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(lead.PostAsJsonAsync("/api/boards/connections", update)));
		update.TeamId = null;
		await Problems.AssertProblemAsync(await lead.PostAsJsonAsync("/api/boards/connections", update), HttpStatusCode.BadRequest, ErrorCodes.Boards.TeamRequired);
		update.TeamId = w.A.Id;
		update.Name = TestData.Unique("Tablero nuevo");
		var created = await lead.PostAsJsonAsync("/api/boards/connections", update);
		Assert.True(created.IsSuccessStatusCode, await created.Content.ReadAsStringAsync());

		// Linking a project of another team to their connection: the project does not exist for them.
		Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(lead.PostAsJsonAsync($"/api/boards/connections/{w.ConnectionA}/links",
			new SaveProjectBoardLinkRequest { ProjectId = w.ProjectC.Id, ExternalProjectId = "x", ImportClosedDays = 30 })));

		// The lead of another team sees their own connection and not this one.
		var otherLead = await LoginAsync(w.LeadCUser);
		var theirs = await ConnectionsAsync(otherLead);
		Assert.Contains(w.ConnectionC, theirs);
		Assert.DoesNotContain(w.ConnectionA, theirs);

		// The administrator (Boards.ConfigureAll) sees and configures them all.
		var admin = await _api.AdminAsync();
		var all = (await admin.GetFromJsonAsync<List<BoardConnectionDto>>("/api/boards/connections"))!;
		Assert.All(new[] { w.ConnectionA, w.ConnectionB, w.ConnectionC }, id => Assert.True(Assert.Single(all, c => c.Id == id).CanManage));

		// A team with board connections cannot be deleted.
		await Problems.AssertProblemAsync(await admin.DeleteAsync($"/api/people/teams/{w.C.Id}"), HttpStatusCode.Conflict, ErrorCodes.People.TeamHasBoardConnections);
	}

	[Fact]
	public async Task Management_sees_every_team_and_completes_any_rag_but_does_not_edit_projects_or_boards()
	{
		var w = await WorldAsync();
		var client = await LoginAsAsync(QuorumPermissions.Roles.Management);

		var people = await PeopleAsync(client);
		Assert.Contains(w.MateA.Id, people);
		Assert.Contains(w.MateC.Id, people);
		var teams = await TeamsAsync(client);
		Assert.Contains(w.C.Id, teams);
		var projects = await ProjectsAsync(client);
		Assert.Contains(w.ProjectC.Id, projects);
		var projectC = (await client.GetFromJsonAsync<ProjectDto>($"/api/projects/{w.ProjectC.Id}"))!;
		Assert.False(projectC.CanEdit);
		Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(client.PostAsJsonAsync($"/api/projects/{w.ProjectC.Id}/assignments",
			new SaveAssignmentRequest { PersonId = w.MateC.Id, From = new DateOnly(2026, 1, 1) })));

		// RAG of any project.
		var saved = await client.PutAsJsonAsync($"/api/reports/rag/projects/{w.ProjectC.Id}/weeks/{Week}", new SaveRagReportRequest { Summary = "Revisado por gerencia." });
		Assert.True(saved.IsSuccessStatusCode, await saved.Content.ReadAsStringAsync());
		Assert.True((await saved.Content.ReadFromJsonAsync<RagReportDto>())!.CanEdit);

		// Hours, absences, clients and reports of the whole company.
		Assert.Equal(HttpStatusCode.OK, await StatusAsync(client.GetAsync($"/api/hours/week?weekStart={Week}&personId={w.MateC.Id}")));
		var calendar = (await client.GetFromJsonAsync<TeamCalendarDto>("/api/absences/calendar?year=2026&month=11"))!;
		Assert.Contains(calendar.People, p => p.PersonId == w.MateC.Id);
		Assert.Equal(HttpStatusCode.OK, await StatusAsync(client.GetAsync($"/api/clients/{w.ClientC.Id}")));
		var filters = (await client.GetFromJsonAsync<ReportFiltersDto>("/api/reports/filters"))!;
		Assert.Contains(filters.Projects, p => p.Id == w.ProjectC.Id);
		Assert.Equal(HttpStatusCode.OK, await StatusAsync(client.GetAsync("/api/reports/costs?from=2026-11-01&to=2026-11-30")));
		Assert.Equal(HttpStatusCode.OK, await StatusAsync(client.GetAsync("/api/reports/profitability?from=2026-11-01&to=2026-11-30")));

		// Without board configuration.
		Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(client.GetAsync("/api/boards/connections")));
	}

	[Fact]
	public async Task Hr_sees_every_person_and_absence_but_no_foreign_project()
	{
		var w = await WorldAsync();
		var client = await LoginAsAsync(QuorumPermissions.Roles.HumanResources);

		Assert.Contains(w.MateC.Id, await PeopleAsync(client));
		Assert.Equal(HttpStatusCode.OK, await StatusAsync(client.GetAsync($"/api/people/{w.MateC.Id}")));
		Assert.Contains(w.C.Id, await TeamsAsync(client));
		var calendar = (await client.GetFromJsonAsync<TeamCalendarDto>("/api/absences/calendar?year=2026&month=11"))!;
		Assert.Contains(calendar.People, p => p.PersonId == w.MateC.Id);
		Assert.Equal(HttpStatusCode.OK, await StatusAsync(client.GetAsync($"/api/feedback/people/{w.MateC.Id}/history")));
		Assert.Equal(HttpStatusCode.OK, await StatusAsync(client.GetAsync($"/api/inventory/people/{w.MateC.Id}/equipment")));

		Assert.DoesNotContain(w.ProjectC.Id, await ProjectsAsync(client));
		Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(client.GetAsync($"/api/projects/{w.ProjectC.Id}")));
		Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(client.GetAsync($"/api/people/{w.MateC.Id}/cost-rates")));
	}

	[Fact]
	public async Task Finance_sees_every_project_client_and_cost_but_does_not_act_on_people()
	{
		var w = await WorldAsync();
		var client = await LoginAsAsync(QuorumPermissions.Roles.Finance);

		Assert.Contains(w.ProjectC.Id, await ProjectsAsync(client));
		Assert.Equal(HttpStatusCode.OK, await StatusAsync(client.GetAsync($"/api/projects/{w.ProjectC.Id}")));
		Assert.Equal(HttpStatusCode.OK, await StatusAsync(client.GetAsync($"/api/clients/{w.ClientC.Id}")));
		Assert.Equal(HttpStatusCode.OK, await StatusAsync(client.GetAsync($"/api/people/{w.MateC.Id}/cost-rates")));
		Assert.Equal(HttpStatusCode.OK, await StatusAsync(client.GetAsync("/api/reports/profitability?from=2026-11-01&to=2026-11-30")));
		var filters = (await client.GetFromJsonAsync<ReportFiltersDto>("/api/reports/filters"))!;
		Assert.Contains(filters.Projects, p => p.Id == w.ProjectC.Id);
		Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(client.GetAsync($"/api/hours/week?weekStart={Week}&personId={w.MateC.Id}")));
	}

	[Fact]
	public async Task The_administrator_sees_everything()
	{
		var w = await WorldAsync();
		var admin = await _api.AdminAsync();

		var people = await PeopleAsync(admin);
		Assert.All(new[] { w.MateA.Id, w.MateB.Id, w.MateC.Id }, id => Assert.Contains(id, people));
		var teams = await TeamsAsync(admin);
		Assert.All(new[] { w.A.Id, w.B.Id, w.C.Id }, id => Assert.Contains(id, teams));
		var projects = await ProjectsAsync(admin);
		Assert.All(new[] { w.ProjectA.Id, w.ProjectB.Id, w.ProjectC.Id }, id => Assert.Contains(id, projects));
		Assert.True((await admin.GetFromJsonAsync<ProjectDto>($"/api/projects/{w.ProjectC.Id}"))!.CanEdit);
		Assert.Equal(HttpStatusCode.OK, await StatusAsync(admin.GetAsync($"/api/people/teams/{w.C.Id}")));
		Assert.Equal(HttpStatusCode.OK, await StatusAsync(admin.GetAsync($"/api/clients/{w.ClientC.Id}")));
		Assert.Equal(HttpStatusCode.OK, await StatusAsync(admin.GetAsync($"/api/hours/week?weekStart={Week}&personId={w.MateC.Id}")));
		Assert.Equal(HttpStatusCode.OK, await StatusAsync(admin.GetAsync($"/api/reports/rag/projects/{w.ProjectC.Id}/weeks/{Week}")));
		var filtered = (await admin.GetFromJsonAsync<PagedResult<ProjectListItemDto>>($"/api/projects?pageSize=500&teamId={w.C.Id}"))!;
		Assert.Equal(w.ProjectC.Id, Assert.Single(filtered.Items).Id);
	}
}
