using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Quorum.Contracts.Comun;
using Quorum.Contracts.Seguridad;
using Quorum.Contracts.Tableros;
using Quorum.IntegrationTests.Infraestructura;
using Quorum.Model.Horas;
using Quorum.Model.Personas;
using Quorum.Model.Tableros;
using Quorum.Services.Comun;
using Quorum.Services.Tableros;
using Quorum.Testing;

namespace Quorum.IntegrationTests.Tableros;

[Collection(ApiCollection.Name)]
public class BoardSyncTests(ApiFixture fixture)
{
	private readonly QuorumApiFactory _api = fixture.Api;

	private DateOnly Today => DateOnly.FromDateTime(_api.Clock.GetUtcNow().UtcDateTime);

	private async Task<(Person Person, HttpClient Client)> CollaboratorAsync(ExternalProvider provider, string externalId, string? email = null)
	{
		var (person, user) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db));
		await _api.WithDbAsync(async db =>
		{
			db.Add(new PersonExternalAccount { PersonId = person.Id, Provider = provider, ExternalId = externalId, Email = email, DisplayName = "Ana Gómez" });
			await db.SaveChangesAsync();
		});
		var (client, _) = await _api.LoginAsync(user.UserName, TestData.DefaultPassword);
		return (person, client);
	}

	[Fact]
	public async Task Azure_sync_is_incremental_maps_assignees_and_deactivates_items_that_leave_the_scope()
	{
		await using var host = await FakeBoardHost.StartAsync();
		var org = "org-" + Guid.NewGuid().ToString("N")[..6];
		var anaId = Guid.NewGuid().ToString();
		var (ana, anaClient) = await CollaboratorAsync(ExternalProvider.AzureDevOps, anaId);
		var project = await _api.WithDbAsync(db => TestData.ProjectAsync(db, null, ana.Id));

		// First pass: three items (one of Ana, one of nobody, one closed). Second pass: only 101 changed and 103 left the scope.
		var pass = 1;
		BoardTestKit.ServeAzure(host, org, Today,
			query => (pass, query.Contains("[System.ChangedDate] >= '", StringComparison.Ordinal)) switch
			{
				(1, _) => [101, 102, 103],
				(_, true) => [101],
				_ => [101, 102],
			},
			id => id switch
			{
				101 => BoardTestKit.AzureItem(101, pass == 1 ? "Implementar login" : "Implementar login con 2FA", assigneeId: anaId,
					changed: pass == 1 ? "2026-12-09T14:30:12Z" : "2026-12-10T09:00:00Z", remaining: pass == 1 ? 5m : 2m),
				102 => BoardTestKit.AzureItem(102, "Revisar permisos", assigneeId: null),
				_ => BoardTestKit.AzureItem(103, "Bug viejo", state: "Closed", type: "Bug", assigneeId: null, changed: "2026-12-01T10:00:00Z"),
			});
		var admin = await _api.AdminAsync();
		var connection = await BoardTestKit.CreateConnectionAsync(admin, BoardTestKit.Azure(host, org));
		var link = await BoardTestKit.LinkAsync(admin, connection.Id, project.Id, BoardTestKit.AzureProjectId, "Quorum", "Quorum\\Backend");

		var first = await BoardTestKit.SyncAsync(admin, connection.Id);
		Assert.Equal(SyncStates.Succeeded, first.Status);
		Assert.Equal(3, first.ItemsUpserted);
		var items = await _api.WithDbAsync(db => db.Set<WorkItem>().AsNoTracking().Where(w => w.ProjectBoardLinkId == link.Id).ToListAsync());
		Assert.Equal(3, items.Count);
		var login = items.Single(i => i.ExternalId == "101");
		Assert.Equal(ana.Id, login.AssigneePersonId);
		Assert.Equal(WorkItemSource.AzureDevOps, login.Source);
		Assert.Equal(StateCategory.InProgress, login.StateCategory);
		Assert.Equal("Sprint 12", login.SprintName);
		Assert.Equal(Today.AddDays(-3), login.SprintStart);
		Assert.Equal(5m, login.RemainingHours);
		Assert.Equal(connection.Id, login.BoardConnectionId);
		var closed = items.Single(i => i.ExternalId == "103");
		Assert.Equal(StateCategory.Done, closed.StateCategory);
		Assert.NotNull(closed.ClosedAt);
		Assert.Contains(host.To("POST", "/wiql"), r => JsonDocument.Parse(r.Body).RootElement.GetProperty("query").GetString()!
			.Contains("[System.AreaPath] UNDER 'Quorum\\Backend'", StringComparison.Ordinal));

		pass = 2;
		var second = await BoardTestKit.SyncAsync(admin, connection.Id);
		Assert.Equal(SyncStates.Succeeded, second.Status);
		Assert.Equal(1, second.ItemsUpserted);
		Assert.Equal(1, second.ItemsDeactivated);
		// The incremental query asked from the last change seen.
		var incremental = host.To("POST", "/wiql").Select(r => JsonDocument.Parse(r.Body).RootElement.GetProperty("query").GetString()!)
			.Last(q => q.Contains("[System.ChangedDate] >= '", StringComparison.Ordinal));
		Assert.Contains("[System.ChangedDate] >= '2026-12-09T14:30:12Z'", incremental, StringComparison.Ordinal);

		var after = await _api.WithDbAsync(db => db.Set<WorkItem>().AsNoTracking().Where(w => w.ProjectBoardLinkId == link.Id).ToListAsync());
		Assert.Equal("Implementar login con 2FA", after.Single(i => i.ExternalId == "101").Title);
		Assert.Equal(2m, after.Single(i => i.ExternalId == "101").RemainingHours);
		Assert.True(after.Single(i => i.ExternalId == "102").IsActive);
		Assert.False(after.Single(i => i.ExternalId == "103").IsActive);

		var status = (await admin.GetFromJsonAsync<BoardConnectionDto>($"/api/boards/connections/{connection.Id}"))!;
		Assert.Equal(SyncStates.Succeeded, status.LastSyncStatus);
		Assert.NotNull(status.LastSyncAt);
		Assert.Equal(2, status.ActiveItemCount);

		// Ana sees her task in "My tasks" (current sprint); the unassigned item is not hers.
		var mine = (await anaClient.GetFromJsonAsync<PagedResult<MyTaskDto>>("/api/boards/my-tasks"))!;
		var task = Assert.Single(mine.Items);
		Assert.Equal("Implementar login con 2FA", task.Title);
		Assert.True(task.InCurrentSprint);
		Assert.Equal(project.Code, task.ProjectCode);
		Assert.Empty((await anaClient.GetFromJsonAsync<PagedResult<MyTaskDto>>("/api/boards/my-tasks?search=permisos"))!.Items);
		Assert.Single((await anaClient.GetFromJsonAsync<PagedResult<MyTaskDto>>("/api/boards/my-tasks?search=2FA"))!.Items);
	}

	[Fact]
	public async Task A_failed_sync_is_recorded_with_its_code_and_the_token_is_not_in_the_error()
	{
		await using var host = await FakeBoardHost.StartAsync();
		var org = "org-" + Guid.NewGuid().ToString("N")[..6];
		host.On("POST", $"/{org}/", _ => new BoardResponse(401, """{"message":"TF400813: The user is not authorized to access this resource."}"""));
		var admin = await _api.AdminAsync();
		var connection = await BoardTestKit.CreateConnectionAsync(admin, BoardTestKit.Azure(host, org));
		var project = await _api.WithDbAsync(db => TestData.ProjectAsync(db));
		await BoardTestKit.LinkAsync(admin, connection.Id, project.Id, BoardTestKit.AzureProjectId, "Quorum");

		var run = await BoardTestKit.SyncAsync(admin, connection.Id);

		Assert.Equal(SyncStates.Failed, run.Status);
		Assert.Equal("boards.authenticationFailed", run.ErrorCode);
		Assert.DoesNotContain(BoardTestKit.AzurePat, run.Error!, StringComparison.Ordinal);
		var status = (await admin.GetFromJsonAsync<BoardConnectionDto>($"/api/boards/connections/{connection.Id}"))!;
		Assert.Equal(SyncStates.Failed, status.LastSyncStatus);
		Assert.Equal("boards.authenticationFailed", status.LastSyncErrorCode);
	}

	[Fact]
	public async Task Jira_sync_pages_by_token_and_publishes_and_withdraws_worklogs()
	{
		await using var host = await FakeBoardHost.StartAsync();
		var site = "sitio-" + Guid.NewGuid().ToString("N")[..6];
		var accountId = "712020:" + Guid.NewGuid().ToString("N")[..8];
		var (ana, anaClient) = await CollaboratorAsync(ExternalProvider.Jira, accountId);
		var project = await _api.WithDbAsync(db => TestData.ProjectAsync(db, null, ana.Id));
		host.On("POST", $"/{site}/rest/api/3/search/jql", r =>
		{
			var body = JsonDocument.Parse(r.Body).RootElement;
			var token = body.TryGetProperty("nextPageToken", out var t) ? t.GetString() : null;
			return BoardResponse.Json(token switch
			{
				null => BoardTestKit.JiraPage([BoardTestKit.JiraIssue(10001, "Pantalla de horas", accountId: accountId, sprintStart: Today.AddDays(-2), sprintEnd: Today.AddDays(8))], "pagina-2"),
				"pagina-2" => BoardTestKit.JiraPage([BoardTestKit.JiraIssue(10002, "Exportar Excel", accountId: accountId)], "pagina-3"),
				_ => BoardTestKit.JiraPage([BoardTestKit.JiraIssue(10003, "Listo hace poco", category: "done", accountId: accountId)], null),
			});
		});
		host.On("POST", $"/{site}/rest/api/3/issue/QRM-1/worklog", r => BoardResponse.Json(
			"""{"id":"100028","issueId":"10001","timeSpentSeconds":9000,"started":"2026-12-09T09:00:00.000+0000"}""", 201));
		host.On("PUT", $"/{site}/rest/api/3/issue/QRM-1/worklog/100028", _ => BoardResponse.Json("""{"id":"100028","issueId":"10001","timeSpentSeconds":10800}"""));
		host.On("DELETE", $"/{site}/rest/api/3/issue/QRM-1/worklog/100028", _ => new BoardResponse(204, string.Empty));

		var admin = await _api.AdminAsync();
		var request = BoardTestKit.Jira(host, site);
		request.PushHoursBack = true;
		var connection = await BoardTestKit.CreateConnectionAsync(admin, request);
		await BoardTestKit.LinkAsync(admin, connection.Id, project.Id, "10000", "Quorum");

		var run = await BoardTestKit.SyncAsync(admin, connection.Id);
		Assert.Equal(SyncStates.Succeeded, run.Status);
		Assert.Equal(3, run.ItemsUpserted);
		var expectedAuth = "Basic " + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("integracion@bassline.test:" + BoardTestKit.JiraToken));
		Assert.All(host.Requests, r => Assert.Equal(expectedAuth, r.Authorization));
		var issue = await _api.WithDbAsync(db => db.Set<WorkItem>().AsNoTracking().SingleAsync(w => w.ProjectId == project.Id && w.ExternalId == "10001"));
		Assert.Equal("QRM-1", issue.ExternalKey);
		Assert.Equal(ana.Id, issue.AssigneePersonId);
		Assert.Equal("QRM Sprint 5", issue.SprintName);
		Assert.Equal(4m, issue.RemainingHours);
		Assert.Equal(5m, issue.StoryPoints);
		Assert.Equal($"{host.BaseUrl}/{site}/browse/QRM-1", issue.Url);
		// The done item stays active until it leaves the scope, and it is not offered in "My tasks".
		var mine = (await anaClient.GetFromJsonAsync<PagedResult<MyTaskDto>>("/api/boards/my-tasks"))!;
		Assert.Equal(["Pantalla de horas", "Exportar Excel"], mine.Items.Select(i => i.Title));

		// Hours on QRM-1: published as a worklog, updated and withdrawn.
		var entryId = await TimeEntryAsync(ana.Id, project.Id, issue.Id, 2.5m, "Revisión del login");
		await PublisherAsync(p => p.PublicarAsync(entryId));
		var post = host.To("POST", "/worklog").Single();
		var body = JsonDocument.Parse(post.Body).RootElement;
		Assert.Equal(9000, body.GetProperty("timeSpentSeconds").GetInt32());
		Assert.Equal("Revisión del login", body.GetProperty("comment").GetProperty("content")[0].GetProperty("content")[0].GetProperty("text").GetString());
		var entry = await _api.WithDbAsync(db => db.Set<TimeEntry>().AsNoTracking().SingleAsync(e => e.Id == entryId));
		Assert.Equal("100028", entry.ExternalWorklogId);
		Assert.NotNull(entry.ExternalSyncedAt);

		await _api.WithDbAsync(db => db.Set<TimeEntry>().Where(e => e.Id == entryId).ExecuteUpdateAsync(s => s.SetProperty(e => e.Hours, 3m)));
		await PublisherAsync(p => p.PublicarAsync(entryId));
		Assert.Single(host.To("PUT", "/worklog/100028"));
		Assert.Single(host.To("POST", "/worklog"));

		await PublisherAsync(p => p.RetirarAsync(entryId));
		Assert.Single(host.To("DELETE", "/worklog/100028"));
		entry = await _api.WithDbAsync(db => db.Set<TimeEntry>().AsNoTracking().SingleAsync(e => e.Id == entryId));
		Assert.Null(entry.ExternalWorklogId);
		Assert.Null(entry.ExternalSyncedAt);
		Assert.False(await _api.WithDbAsync(db => db.Set<PublishedWorklog>().AnyAsync(p => p.TimeEntryId == entryId)));
	}

	[Fact]
	public async Task Azure_hours_are_pushed_only_with_push_hours_back_and_withdrawn_after_the_entry_is_deleted()
	{
		await using var host = await FakeBoardHost.StartAsync();
		var org = "org-" + Guid.NewGuid().ToString("N")[..6];
		var (ana, _) = await CollaboratorAsync(ExternalProvider.AzureDevOps, Guid.NewGuid().ToString(), "ana-" + org + "@bassline.test");
		var project = await _api.WithDbAsync(db => TestData.ProjectAsync(db, null, ana.Id));
		BoardTestKit.ServeAzure(host, org, Today, _ => [101], _ => BoardTestKit.AzureItem(101, "Implementar login", assigneeId: "id-que-no-esta",
			assigneeEmail: "ana-" + org + "@bassline.test"));
		var rev = 4;
		decimal completed = 3m, remaining = 5m;
		host.On("GET", $"/{org}/_apis/wit/workitems/101", _ => BoardResponse.Json(
			$$$"""{"id":101,"rev":{{{rev}}},"fields":{"Microsoft.VSTS.Scheduling.CompletedWork":{{{completed.ToString(CultureInfo.InvariantCulture)}}},"Microsoft.VSTS.Scheduling.RemainingWork":{{{remaining.ToString(CultureInfo.InvariantCulture)}}}}}"""));
		host.On("PATCH", $"/{org}/_apis/wit/workitems/101", r =>
		{
			var ops = JsonDocument.Parse(r.Body).RootElement.EnumerateArray().ToList();
			foreach (var op in ops.Where(o => o.GetProperty("op").GetString() == "add"))
			{
				if (op.GetProperty("path").GetString()!.EndsWith("CompletedWork", StringComparison.Ordinal))
					completed = op.GetProperty("value").GetDecimal();
				else
					remaining = op.GetProperty("value").GetDecimal();
			}
			rev++;
			return BoardResponse.Json("""{"id":101}""");
		});

		var admin = await _api.AdminAsync();
		var connection = await BoardTestKit.CreateConnectionAsync(admin, BoardTestKit.Azure(host, org));
		await BoardTestKit.LinkAsync(admin, connection.Id, project.Id, BoardTestKit.AzureProjectId, "Quorum");
		await BoardTestKit.SyncAsync(admin, connection.Id);
		var item = await _api.WithDbAsync(db => db.Set<WorkItem>().AsNoTracking().SingleAsync(w => w.ProjectId == project.Id && w.ExternalId == "101"));
		// Mapped by the e-mail of the external account.
		Assert.Equal(ana.Id, item.AssigneePersonId);

		var entryId = await TimeEntryAsync(ana.Id, project.Id, item.Id, 6m, null);

		// Without PushHoursBack nothing goes to the board.
		await PublisherAsync(p => p.PublicarAsync(entryId));
		Assert.Empty(host.To("PATCH", "/workitems/101"));

		var update = BoardTestKit.Azure(host, org);
		update.Name = connection.Name;
		update.Token = null;
		update.PushHoursBack = true;
		Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"/api/boards/connections/{connection.Id}", update)).StatusCode);

		await PublisherAsync(p => p.PublicarAsync(entryId));
		Assert.Equal(9m, completed);
		Assert.Equal(0m, remaining);
		var record = await _api.WithDbAsync(db => db.Set<PublishedWorklog>().AsNoTracking().SingleAsync(p => p.TimeEntryId == entryId));
		Assert.Equal(5m, record.RemainingSubtracted);
		Assert.NotNull((await _api.WithDbAsync(db => db.Set<TimeEntry>().AsNoTracking().SingleAsync(e => e.Id == entryId))).ExternalSyncedAt);

		// Publishing again without changes does not touch the board.
		await PublisherAsync(p => p.PublicarAsync(entryId));
		Assert.Single(host.To("PATCH", "/workitems/101"));

		// The entry is deleted (by Horas) and then withdrawn: completed goes back and remaining is restored.
		await _api.WithDbAsync(db => db.Set<TimeEntry>().Where(e => e.Id == entryId).ExecuteDeleteAsync());
		await PublisherAsync(p => p.RetirarAsync(entryId));
		Assert.Equal(3m, completed);
		Assert.Equal(5m, remaining);
		Assert.False(await _api.WithDbAsync(db => db.Set<PublishedWorklog>().AnyAsync(p => p.TimeEntryId == entryId)));
	}

	[Fact]
	public async Task A_board_failure_while_publishing_is_kept_and_not_thrown()
	{
		await using var host = await FakeBoardHost.StartAsync();
		var org = "org-" + Guid.NewGuid().ToString("N")[..6];
		var anaId = Guid.NewGuid().ToString();
		var (ana, _) = await CollaboratorAsync(ExternalProvider.AzureDevOps, anaId);
		var project = await _api.WithDbAsync(db => TestData.ProjectAsync(db, null, ana.Id));
		BoardTestKit.ServeAzure(host, org, Today, _ => [101], _ => BoardTestKit.AzureItem(101, "Implementar login", assigneeId: anaId));
		host.On("GET", $"/{org}/_apis/wit/workitems/101", _ => new BoardResponse(500, """{"message":"TF246017: Azure DevOps Server cannot connect to the database."}"""));
		var admin = await _api.AdminAsync();
		var request = BoardTestKit.Azure(host, org);
		request.PushHoursBack = true;
		var connection = await BoardTestKit.CreateConnectionAsync(admin, request);
		await BoardTestKit.LinkAsync(admin, connection.Id, project.Id, BoardTestKit.AzureProjectId, "Quorum");
		await BoardTestKit.SyncAsync(admin, connection.Id);
		var item = await _api.WithDbAsync(db => db.Set<WorkItem>().AsNoTracking().SingleAsync(w => w.ProjectId == project.Id && w.ExternalId == "101"));
		var entryId = await TimeEntryAsync(ana.Id, project.Id, item.Id, 1m, null);

		await PublisherAsync(p => p.PublicarAsync(entryId));

		var record = await _api.WithDbAsync(db => db.Set<PublishedWorklog>().AsNoTracking().SingleAsync(p => p.TimeEntryId == entryId));
		Assert.Null(record.PublishedAt);
		Assert.Contains("TF246017", record.LastError, StringComparison.Ordinal);
		Assert.Null((await _api.WithDbAsync(db => db.Set<TimeEntry>().AsNoTracking().SingleAsync(e => e.Id == entryId))).ExternalSyncedAt);
	}

	private async Task PublisherAsync(Func<IPublicadorDeHorasExternas, Task> action)
	{
		await using var scope = _api.Services.CreateAsyncScope();
		var publisher = scope.ServiceProvider.GetServices<IPublicadorDeHorasExternas>().OfType<ExternalHoursPublisher>().Single();
		await action(publisher);
	}

	private Task<Guid> TimeEntryAsync(Guid personId, Guid projectId, Guid workItemId, decimal hours, string? comment) => _api.WithDbAsync(async db =>
	{
		var date = new DateOnly(2026, 12, 9);
		var sheet = new Timesheet { PersonId = personId, WeekStart = date.AddDays(-(((int)date.DayOfWeek + 6) % 7)), Status = TimesheetStatus.Draft };
		var entry = new TimeEntry { Timesheet = sheet, PersonId = personId, Date = date, ProjectId = projectId, WorkItemId = workItemId, Hours = hours, Comment = comment, IsBillable = true };
		db.Add(entry);
		await db.SaveChangesAsync();
		return entry.Id;
	});
}
