using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Quorum.Contracts.Comun;
using Quorum.Contracts.Personas;
using Quorum.Contracts.Seguridad;
using Quorum.IntegrationTests.Infraestructura;
using Quorum.Model.Personas;
using Quorum.Testing;

namespace Quorum.IntegrationTests.Personas;

[Collection(ApiCollection.Name)]
public class PeopleApiTests(ApiFixture fixture)
{
	private readonly QuorumApiFactory _api = fixture.Api;

	private async Task<HttpClient> LoginAsAsync(Guid? personId, params string[] roles)
	{
		var user = await _api.WithDbAsync(db => TestData.UserAsync(db, personId: personId, roles: roles));
		return (await _api.LoginAsync(user.UserName, TestData.DefaultPassword)).Client;
	}

	private async Task<Guid> JobRoleIdAsync() => await _api.WithDbAsync(async db => (await db.Set<JobRole>().FirstOrDefaultAsync() ?? await TestData.JobRoleAsync(db)).Id);

	private async Task<SavePersonRequest> NewPersonAsync(string? first = null)
	{
		var name = first ?? TestData.Unique("Nueva");
		return new SavePersonRequest
		{
			FirstName = name,
			LastName = "Directorio",
			Email = $"{name.ToLowerInvariant()}@quorum.test",
			HireDate = new DateOnly(2025, 2, 1),
			JobRoleId = await JobRoleIdAsync(),
		};
	}

	[Fact]
	public async Task Admin_creates_updates_and_reads_a_person_card()
	{
		var admin = await _api.AdminAsync();
		var request = await NewPersonAsync();
		var created = (await (await admin.PostAsJsonAsync("/api/personas", request)).Content.ReadFromJsonAsync<PersonDto>())!;
		Assert.Equal($"{request.FirstName} Directorio", created.FullName);
		Assert.True(created.CanEdit);
		Assert.True(created.CanSeeCosts);

		request.Phone = "+54 11 5555-0000";
		request.IsExternal = true;
		request.ExternalCompany = "Consultora SA";
		var updated = await admin.PutAsJsonAsync($"/api/personas/{created.Id}", request);
		Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

		var card = (await admin.GetFromJsonAsync<PersonDto>($"/api/personas/{created.Id}"))!;
		Assert.Equal("Consultora SA", card.ExternalCompany);
		Assert.Equal("+54 11 5555-0000", card.Phone);

		var list = (await admin.GetFromJsonAsync<PagedResult<PersonListItemDto>>($"/api/personas?search={request.FirstName}&external=true"))!;
		Assert.Single(list.Items);
	}

	[Fact]
	public async Task Email_of_an_active_person_cannot_be_repeated()
	{
		var admin = await _api.AdminAsync();
		var existing = await _api.WithDbAsync(db => TestData.PersonAsync(db));
		var request = await NewPersonAsync();
		request.Email = existing.Email.ToUpperInvariant();
		await Problemas.AssertProblemaAsync(await admin.PostAsJsonAsync("/api/personas", request), HttpStatusCode.Conflict, "people.duplicateEmail");
	}

	[Fact]
	public async Task The_manager_cannot_form_a_cycle()
	{
		var admin = await _api.AdminAsync();
		var boss = await _api.WithDbAsync(db => TestData.PersonAsync(db));
		var middle = await _api.WithDbAsync(db => TestData.PersonAsync(db, managerId: boss.Id));
		var bottom = await _api.WithDbAsync(db => TestData.PersonAsync(db, managerId: middle.Id));

		var request = new SavePersonRequest
		{
			FirstName = boss.FirstName, LastName = boss.LastName, Email = boss.Email, HireDate = boss.HireDate, JobRoleId = boss.JobRoleId, ManagerId = bottom.Id,
		};
		await Problemas.AssertProblemaAsync(await admin.PutAsJsonAsync($"/api/personas/{boss.Id}", request), HttpStatusCode.BadRequest, "people.managerCycle");
		request.ManagerId = boss.Id;
		await Problemas.AssertProblemaAsync(await admin.PutAsJsonAsync($"/api/personas/{boss.Id}", request), HttpStatusCode.BadRequest, "people.selfManager");
	}

	[Fact]
	public async Task A_manager_only_sees_their_people_in_the_directory()
	{
		var (manager, managerUser) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.GestorDeProyectos));
		var report = await _api.WithDbAsync(db => TestData.PersonAsync(db, managerId: manager.Id));
		var stranger = await _api.WithDbAsync(db => TestData.PersonAsync(db));
		var client = (await _api.LoginAsync(managerUser.UserName, TestData.DefaultPassword)).Client;

		var list = (await client.GetFromJsonAsync<PagedResult<PersonListItemDto>>("/api/personas?pageSize=200"))!;
		Assert.Contains(list.Items, p => p.Id == report.Id);
		Assert.Contains(list.Items, p => p.Id == manager.Id);
		Assert.DoesNotContain(list.Items, p => p.Id == stranger.Id);

		Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/personas/{report.Id}")).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/personas/{stranger.Id}")).StatusCode);
		var chart = (await client.GetFromJsonAsync<List<OrgChartNodeDto>>("/api/personas/org-chart"))!;
		Assert.Contains(chart, n => n.Id == report.Id && n.ManagerId == manager.Id);
		Assert.DoesNotContain(chart, n => n.Id == stranger.Id);

		// Without Personas.Editar, no editing; without Personas.VerCostos, no costs.
		Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync($"/api/personas/{report.Id}", await NewPersonAsync())).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/personas/{report.Id}/cost-rates")).StatusCode);
	}

	[Fact]
	public async Task A_collaborator_has_no_directory()
	{
		var person = await _api.WithDbAsync(db => TestData.PersonAsync(db));
		var client = await LoginAsAsync(person.Id, QuorumPermissions.Roles.Colaborador);
		Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/personas")).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/personas/{person.Id}")).StatusCode);
	}

	[Fact]
	public async Task Finance_loads_cost_history_with_hourly_cost()
	{
		var person = await _api.WithDbAsync(db => TestData.PersonAsync(db));
		var finance = await LoginAsAsync(null, QuorumPermissions.Roles.Finanzas);

		var first = await finance.PostAsJsonAsync($"/api/personas/{person.Id}/cost-rates", new SaveCostRateRequest { ValidFrom = new DateOnly(2025, 1, 1), MonthlyCost = 1_680_000m, Currency = "ARS" });
		Assert.Equal(HttpStatusCode.OK, first.StatusCode);
		var rate = (await first.Content.ReadFromJsonAsync<PersonCostRateDto>())!;
		Assert.Equal(168m, rate.MonthlyHours);
		Assert.Equal(10_000m, rate.HourlyCost);

		await finance.PostAsJsonAsync($"/api/personas/{person.Id}/cost-rates", new SaveCostRateRequest { ValidFrom = new DateOnly(2025, 7, 1), MonthlyCost = 2_000_000m, Currency = "ARS", MonthlyHours = 160m });
		var history = (await finance.GetFromJsonAsync<List<PersonCostRateDto>>($"/api/personas/{person.Id}/cost-rates"))!;
		Assert.Equal(2, history.Count);
		Assert.Equal(new DateOnly(2025, 6, 30), history.Single(h => h.ValidFrom == new DateOnly(2025, 1, 1)).ValidTo);
		Assert.Equal(12_500m, history[0].HourlyCost);

		var duplicate = await finance.PostAsJsonAsync($"/api/personas/{person.Id}/cost-rates", new SaveCostRateRequest { ValidFrom = new DateOnly(2025, 7, 1), MonthlyCost = 1m, Currency = "ARS" });
		await Problemas.AssertProblemaAsync(duplicate, HttpStatusCode.Conflict, "people.duplicateCostRate");

		var hr = await LoginAsAsync(null, QuorumPermissions.Roles.Rrhh);
		Assert.Equal(HttpStatusCode.Forbidden, (await hr.GetAsync($"/api/personas/{person.Id}/cost-rates")).StatusCode);
	}

	[Fact]
	public async Task An_external_account_maps_to_a_single_person()
	{
		var admin = await _api.AdminAsync();
		var ana = await _api.WithDbAsync(db => TestData.PersonAsync(db));
		var beto = await _api.WithDbAsync(db => TestData.PersonAsync(db));
		var externalId = TestData.Unique("ado");
		var ok = await admin.PostAsJsonAsync($"/api/personas/{ana.Id}/external-accounts", new SaveExternalAccountRequest { Provider = "AzureDevOps", ExternalId = externalId, Email = "ana@empresa.test" });
		Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
		var again = await admin.PostAsJsonAsync($"/api/personas/{beto.Id}/external-accounts", new SaveExternalAccountRequest { Provider = "AzureDevOps", ExternalId = externalId });
		await Problemas.AssertProblemaAsync(again, HttpStatusCode.Conflict, "people.duplicateExternalAccount");
		var otherProvider = await admin.PostAsJsonAsync($"/api/personas/{beto.Id}/external-accounts", new SaveExternalAccountRequest { Provider = "Jira", ExternalId = externalId });
		Assert.Equal(HttpStatusCode.OK, otherProvider.StatusCode);

		var card = (await admin.GetFromJsonAsync<PersonDto>($"/api/personas/{ana.Id}"))!;
		Assert.Single(card.ExternalAccounts);
	}

	[Fact]
	public async Task Catalogs_and_teams_with_member_periods()
	{
		var admin = await _api.AdminAsync();
		var role = (await (await admin.PostAsJsonAsync("/api/personas/job-roles", new SaveJobRoleRequest { Name = TestData.Unique("QA"), Hierarchy = 3, Color = "#10B981" }))
			.Content.ReadFromJsonAsync<JobRoleDto>())!;
		var seniority = await admin.PostAsJsonAsync("/api/personas/seniorities", new SaveSeniorityRequest { Name = TestData.Unique("Senior"), Order = 3 });
		Assert.Equal(HttpStatusCode.OK, seniority.StatusCode);
		var dup = await admin.PostAsJsonAsync("/api/personas/job-roles", new SaveJobRoleRequest { Name = role.Name.ToUpperInvariant() });
		await Problemas.AssertProblemaAsync(dup, HttpStatusCode.Conflict, "people.duplicateName");

		var person = await _api.WithDbAsync(async db =>
		{
			var p = await TestData.PersonAsync(db);
			p.JobRoleId = role.Id;
			await db.SaveChangesAsync();
			return p;
		});
		await Problemas.AssertProblemaAsync(await admin.DeleteAsync($"/api/personas/job-roles/{role.Id}"), HttpStatusCode.Conflict, "people.jobRoleInUse");

		var team = (await (await admin.PostAsJsonAsync("/api/personas/teams", new SaveTeamRequest { Name = TestData.Unique("Equipo"), LeadPersonId = person.Id }))
			.Content.ReadFromJsonAsync<TeamDto>())!;
		var member = await admin.PostAsJsonAsync($"/api/personas/teams/{team.Id}/members", new SaveTeamMemberRequest { PersonId = person.Id, From = new DateOnly(2025, 1, 1), To = new DateOnly(2025, 12, 31) });
		Assert.Equal(HttpStatusCode.OK, member.StatusCode);
		var overlap = await admin.PostAsJsonAsync($"/api/personas/teams/{team.Id}/members", new SaveTeamMemberRequest { PersonId = person.Id, From = new DateOnly(2025, 6, 1) });
		await Problemas.AssertProblemaAsync(overlap, HttpStatusCode.Conflict, "people.overlappingMembership");
		var later = await admin.PostAsJsonAsync($"/api/personas/teams/{team.Id}/members", new SaveTeamMemberRequest { PersonId = person.Id, From = new DateOnly(2026, 1, 1) });
		Assert.Equal(HttpStatusCode.OK, later.StatusCode);

		var detail = (await admin.GetFromJsonAsync<TeamDto>($"/api/personas/teams/{team.Id}"))!;
		Assert.Equal(2, detail.Members.Count);
		var teams = (await admin.GetFromJsonAsync<List<TeamListItemDto>>("/api/personas/teams"))!;
		Assert.Equal(1, teams.Single(t => t.Id == team.Id).CurrentMembers);

		var hr = await LoginAsAsync(null, QuorumPermissions.Roles.GestorDeProyectos);
		Assert.Equal(HttpStatusCode.Forbidden, (await hr.PostAsJsonAsync("/api/personas/teams", new SaveTeamRequest { Name = TestData.Unique("X") })).StatusCode);
	}

	[Fact]
	public async Task Profile_edits_contact_data_and_avatar()
	{
		var (person, user) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db));
		var client = (await _api.LoginAsync(user.UserName, TestData.DefaultPassword)).Client;

		var profile = (await client.GetFromJsonAsync<ProfileDto>("/api/personas/profile"))!;
		Assert.Equal(person.Id, profile.PersonId);
		Assert.False(profile.HasAvatar);

		var updated = await client.PutAsJsonAsync("/api/personas/profile", new UpdateProfileRequest { Phone = "1234", Location = "Rosario" });
		Assert.Equal("Rosario", (await updated.Content.ReadFromJsonAsync<ProfileDto>())!.Location);

		var png = Convert.ToBase64String([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
		Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync("/api/personas/profile/avatar", new AvatarDto { ContentType = "image/png", Base64 = png })).StatusCode);
		var avatar = (await client.GetFromJsonAsync<AvatarDto>("/api/personas/profile/avatar"))!;
		Assert.Equal(png, avatar.Base64);
		var bad = await client.PutAsJsonAsync("/api/personas/profile/avatar", new AvatarDto { ContentType = "text/html", Base64 = png });
		await Problemas.AssertProblemaAsync(bad, HttpStatusCode.BadRequest, "people.invalidAvatar");

		Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync("/api/personas/profile/avatar")).StatusCode);
		Assert.Equal(string.Empty, (await client.GetFromJsonAsync<AvatarDto>("/api/personas/profile/avatar"))!.Base64);

		var noPerson = await LoginAsAsync(null, QuorumPermissions.Roles.Colaborador);
		await Problemas.AssertProblemaAsync(await noPerson.GetAsync("/api/personas/profile"), HttpStatusCode.NotFound, "people.noLinkedPerson");
	}
}
