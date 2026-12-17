using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Quorum.Contracts.Common;
using Quorum.Contracts.Errors;
using Quorum.Contracts.Security;
using Quorum.Contracts.Boards;
using Quorum.IntegrationTests.Infrastructure;
using Quorum.Model.Security;
using Quorum.Model.Boards;
using Quorum.Testing;

namespace Quorum.IntegrationTests.Boards;

[Collection(ApiCollection.Name)]
public class BoardConnectionsTests(ApiFixture fixture)
{
	private readonly QuorumApiFactory _api = fixture.Api;

	[Fact]
	public async Task The_token_is_stored_encrypted_and_never_returned()
	{
		await using var host = await FakeBoardHost.StartAsync();
		var admin = await _api.AdminAsync();

		var response = await admin.PostAsJsonAsync("/api/boards/connections", BoardTestKit.Azure(host, "org-secreto"));
		var raw = await response.Content.ReadAsStringAsync();
		Assert.Equal(HttpStatusCode.OK, response.StatusCode);
		Assert.DoesNotContain(BoardTestKit.AzurePat, raw, StringComparison.Ordinal);
		var created = (await response.Content.ReadFromJsonAsync<BoardConnectionDto>())!;
		Assert.True(created.HasToken);

		var list = await admin.GetStringAsync("/api/boards/connections");
		Assert.DoesNotContain(BoardTestKit.AzurePat, list, StringComparison.Ordinal);

		var stored = await _api.WithDbAsync(db => db.Set<BoardConnection>().AsNoTracking().SingleAsync(c => c.Id == created.Id));
		Assert.NotNull(stored.EncryptedToken);
		Assert.DoesNotContain(BoardTestKit.AzurePat, stored.EncryptedToken, StringComparison.Ordinal);
		var protector = _api.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector("Quorum.Boards");
		Assert.Equal(BoardTestKit.AzurePat, protector.Unprotect(stored.EncryptedToken!));

		// Updating without token keeps the stored one; the audit log does not carry it either.
		var update = BoardTestKit.Azure(host, "org-secreto");
		update.Name = created.Name;
		update.Token = null;
		update.PushHoursBack = true;
		Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"/api/boards/connections/{created.Id}", update)).StatusCode);
		var again = await _api.WithDbAsync(db => db.Set<BoardConnection>().AsNoTracking().SingleAsync(c => c.Id == created.Id));
		Assert.Equal(BoardTestKit.AzurePat, protector.Unprotect(again.EncryptedToken!));
		Assert.True(again.PushHoursBack);
		var audit = await _api.WithDbAsync(db => db.Set<AuditLog>().AsNoTracking().Where(a => a.EntityId == created.Id.ToString()).ToListAsync());
		Assert.NotEmpty(audit);
		Assert.All(audit, a => Assert.DoesNotContain(BoardTestKit.AzurePat, a.Data ?? string.Empty, StringComparison.Ordinal));
	}

	[Fact]
	public async Task Testing_a_connection_reports_projects_or_the_authentication_error()
	{
		await using var host = await FakeBoardHost.StartAsync();
		BoardTestKit.ServeAzure(host, "org-prueba", new DateOnly(2026, 12, 10), _ => [], _ => "");
		var admin = await _api.AdminAsync();

		var ok = (await (await admin.PostAsJsonAsync("/api/boards/connections/test", new TestBoardConnectionRequest
		{
			Provider = BoardProviders.AzureDevOps, BaseUrl = $"{host.BaseUrl}/org-prueba", Token = BoardTestKit.AzurePat,
		})).Content.ReadFromJsonAsync<BoardTestResultDto>())!;
		Assert.True(ok.Success, ok.Error);
		Assert.Equal(1, ok.ProjectCount);
		Assert.Equal("org-prueba", ok.AccountName);
		Assert.All(host.Requests, r => Assert.StartsWith("Basic ", r.Authorization, StringComparison.Ordinal));

		host.On("GET", "/org-prueba/_apis/projects", _ => new BoardResponse(401, """{"message":"TF400813: The user is not authorized."}"""));
		var failed = (await (await admin.PostAsJsonAsync("/api/boards/connections/test", new TestBoardConnectionRequest
		{
			Provider = BoardProviders.AzureDevOps, BaseUrl = $"{host.BaseUrl}/org-prueba", Token = "otro",
		})).Content.ReadFromJsonAsync<BoardTestResultDto>())!;
		Assert.False(failed.Success);
		Assert.Equal(ErrorCodes.Boards.AuthenticationFailed, failed.ErrorCode);

		// With the id of a saved connection and no token, the stored token is used.
		host.OnJson("GET", "/org-prueba/_apis/projects", """{"count":0,"value":[]}""");
		var saved = await BoardTestKit.CreateConnectionAsync(admin, BoardTestKit.Azure(host, "org-prueba"));
		var before = host.Requests.Count;
		var withStored = (await (await admin.PostAsJsonAsync("/api/boards/connections/test", new TestBoardConnectionRequest
		{
			ConnectionId = saved.Id, Provider = BoardProviders.AzureDevOps, BaseUrl = saved.BaseUrl,
		})).Content.ReadFromJsonAsync<BoardTestResultDto>())!;
		Assert.True(withStored.Success, withStored.Error);
		var expected = "Basic " + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(":" + BoardTestKit.AzurePat));
		Assert.Equal(expected, host.Requests.Skip(before).First().Authorization);
	}

	[Fact]
	public async Task Name_url_and_jira_email_are_validated()
	{
		await using var host = await FakeBoardHost.StartAsync();
		var admin = await _api.AdminAsync();
		var first = await BoardTestKit.CreateConnectionAsync(admin, BoardTestKit.Azure(host, "org-dup"));

		var duplicate = BoardTestKit.Azure(host, "org-dup");
		duplicate.Name = first.Name.ToUpperInvariant();
		await Problems.AssertProblemAsync(await admin.PostAsJsonAsync("/api/boards/connections", duplicate), HttpStatusCode.Conflict, ErrorCodes.Boards.ConnectionNameTaken);

		var insecure = BoardTestKit.Azure(host, "org");
		insecure.BaseUrl = "http://dev.azure.com/bassline";
		await Problems.AssertProblemAsync(await admin.PostAsJsonAsync("/api/boards/connections", insecure), HttpStatusCode.BadRequest, ErrorCodes.Validation);

		var jira = BoardTestKit.Jira(host, "sitio");
		jira.UserEmail = null;
		await Problems.AssertProblemAsync(await admin.PostAsJsonAsync("/api/boards/connections", jira), HttpStatusCode.BadRequest, ErrorCodes.Validation);

		var noToken = BoardTestKit.Azure(host, "org");
		noToken.Token = null;
		await Problems.AssertProblemAsync(await admin.PostAsJsonAsync("/api/boards/connections", noToken), HttpStatusCode.BadRequest, ErrorCodes.Boards.TokenRequired);
	}

	[Fact]
	public async Task A_collaborator_cannot_see_or_configure_boards_and_a_manager_can_only_sync()
	{
		await using var host = await FakeBoardHost.StartAsync();
		BoardTestKit.ServeAzure(host, "org-perm", new DateOnly(2026, 12, 10), _ => [], _ => "");
		var admin = await _api.AdminAsync();
		var connection = await BoardTestKit.CreateConnectionAsync(admin, BoardTestKit.Azure(host, "org-perm"));

		var (_, collaboratorUser) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db));
		var (collaborator, _) = await _api.LoginAsync(collaboratorUser.UserName, TestData.DefaultPassword);
		Assert.Equal(HttpStatusCode.Forbidden, (await collaborator.GetAsync("/api/boards/connections")).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await collaborator.PostAsJsonAsync("/api/boards/connections", BoardTestKit.Azure(host, "x"))).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await collaborator.PostAsync($"/api/boards/connections/{connection.Id}/sync", null)).StatusCode);

		// A project manager who is a member (not the lead) of the owning team sees and syncs the connection but does not configure it.
		var (managerPerson, managerUser) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.ProjectManager));
		await _api.WithDbAsync(async db =>
		{
			db.Add(new Quorum.Model.People.TeamMember { TeamId = BoardTestKit.TeamId, PersonId = managerPerson.Id, From = new DateOnly(2020, 1, 1) });
			await db.SaveChangesAsync();
		});
		var (manager, _) = await _api.LoginAsync(managerUser.UserName, TestData.DefaultPassword);
		var seen = (await manager.GetFromJsonAsync<List<BoardConnectionDto>>("/api/boards/connections"))!;
		Assert.False(Assert.Single(seen, c => c.Id == connection.Id).CanManage);
		Assert.Equal(HttpStatusCode.Forbidden, (await manager.PutAsJsonAsync($"/api/boards/connections/{connection.Id}", BoardTestKit.Azure(host, "x"))).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await manager.DeleteAsync($"/api/boards/connections/{connection.Id}")).StatusCode);
		var run = await BoardTestKit.SyncAsync(manager, connection.Id);
		Assert.Equal(SyncStates.Succeeded, run.Status);
		Assert.Equal(managerUser.UserName, run.Trigger);
		var runs = (await manager.GetFromJsonAsync<PagedResult<SyncRunDto>>($"/api/boards/connections/{connection.Id}/runs"))!;
		Assert.Single(runs.Items);

		// A project manager of another team does not even see it.
		var (_, strangerUser) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.ProjectManager));
		var (stranger, _) = await _api.LoginAsync(strangerUser.UserName, TestData.DefaultPassword);
		Assert.DoesNotContain((await stranger.GetFromJsonAsync<List<BoardConnectionDto>>("/api/boards/connections"))!, c => c.Id == connection.Id);
		Assert.Equal(HttpStatusCode.NotFound, (await stranger.PostAsync($"/api/boards/connections/{connection.Id}/sync", null)).StatusCode);
		Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/api/boards/connections/{connection.Id}/runs")).StatusCode);
	}

	[Fact]
	public async Task Remote_projects_are_listed_and_links_cannot_be_duplicated()
	{
		await using var host = await FakeBoardHost.StartAsync();
		host.OnJson("GET", "/sitio-proy/rest/api/3/project/search",
			"""{"startAt":0,"maxResults":50,"total":2,"isLast":true,"values":[{"id":"10000","key":"QRM","name":"Quorum"},{"id":"10001","key":"TEC","name":"Tecton"}]}""");
		var admin = await _api.AdminAsync();
		var connection = await BoardTestKit.CreateConnectionAsync(admin, BoardTestKit.Jira(host, "sitio-proy"));

		var projects = (await admin.GetFromJsonAsync<List<RemoteProjectDto>>($"/api/boards/connections/{connection.Id}/remote-projects"))!;
		Assert.Contains(projects, p => p is { Id: "10000", Key: "QRM" });

		var project = await _api.WithDbAsync(db => TestData.ProjectAsync(db));
		var link = await BoardTestKit.LinkAsync(admin, connection.Id, project.Id, "10000", "Quorum", "labels = horas");
		Assert.Equal(project.Code, link.ProjectCode);
		await Problems.AssertProblemAsync(await admin.PostAsJsonAsync($"/api/boards/connections/{connection.Id}/links", new SaveProjectBoardLinkRequest
		{
			ProjectId = project.Id, ExternalProjectId = "10000", ImportClosedDays = 10,
		}), HttpStatusCode.Conflict, ErrorCodes.Boards.LinkDuplicated);

		var updated = await admin.PutAsJsonAsync($"/api/boards/links/{link.Id}", new SaveProjectBoardLinkRequest
		{
			ProjectId = project.Id, ExternalProjectId = "10000", ExternalProjectName = "Quorum", Filter = null, ImportClosedDays = 60,
		});
		Assert.Equal(60, (await updated.Content.ReadFromJsonAsync<ProjectBoardLinkDto>())!.ImportClosedDays);

		// Remote failure: 502 with the code of the board (not a 401 that would close the session of the web).
		host.On("GET", "/sitio-proy/rest/api/3/project/search", _ => new BoardResponse(401, """{"errorMessages":["Unauthorized"]}"""));
		await Problems.AssertProblemAsync(await admin.GetAsync($"/api/boards/connections/{connection.Id}/remote-projects"), HttpStatusCode.BadGateway,
			ErrorCodes.Boards.AuthenticationFailed);

		Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/boards/links/{link.Id}")).StatusCode);
		Assert.Empty((await admin.GetFromJsonAsync<List<ProjectBoardLinkDto>>($"/api/boards/connections/{connection.Id}/links"))!);
		Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/boards/connections/{connection.Id}")).StatusCode);
		Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/boards/connections/{connection.Id}")).StatusCode);
	}
}
