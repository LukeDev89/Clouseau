using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Quorum.Model.Tableros;
using Quorum.Services.Tableros.Providers;

namespace Quorum.UnitTests.Tableros;

public class AzureDevOpsProviderTests
{
	private const string Org = "/bassline";
	private const string ProjectId = "6ce954b1-ce1f-45d1-b94d-e6bf2464ba2c";
	private static readonly BoardCredentials Credentials = new(BoardProvider.AzureDevOps, "https://dev.azure.com/bassline/", null, "pat-secreto");
	private static readonly BoardLinkScope Link = new(ProjectId, "Quorum", "Quorum\\Backend", 30);

	private static (AzureDevOpsBoardProvider Provider, FakeBoardServer Server) Create(int maxRetries = 2)
	{
		var server = new FakeBoardServer();
		return (new AzureDevOpsBoardProvider(server.Factory(maxRetries), NullLogger<AzureDevOpsBoardProvider>.Instance), server);
	}

	private static FakeBoardServer WithItems(FakeBoardServer server, IEnumerable<int> ids)
	{
		server.OnJson(HttpMethod.Post, $"{Org}/{ProjectId}/_apis/wit/wiql", BoardSamples.AzureWiql(ids));
		server.On(HttpMethod.Post, $"{Org}/{ProjectId}/_apis/wit/workitemsbatch", r => FakeBoardServer.Json(BoardSamples.AzureBatchFor(r.Body)));
		server.OnJson(HttpMethod.Get, $"{Org}/{ProjectId}/_apis/wit/classificationnodes/Iterations", BoardSamples.AzureIterations);
		return server;
	}

	[Fact]
	public async Task Each_request_carries_basic_auth_with_empty_user_and_the_pat()
	{
		var (provider, server) = Create();
		server.OnJson(HttpMethod.Get, $"{Org}/_apis/projects", BoardSamples.AzureProjectsPage1);

		var result = await provider.TestConnectionAsync(Credentials);

		Assert.Equal("bassline", result.AccountName);
		Assert.Equal(2, result.ProjectCount);
		var expected = "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes(":pat-secreto"));
		Assert.All(server.Requests, r => Assert.Equal(expected, r.Authorization));
	}

	[Fact]
	public async Task Projects_follow_the_continuation_token()
	{
		var (provider, server) = Create();
		server.On(HttpMethod.Get, $"{Org}/_apis/projects", r =>
		{
			if (r.PathAndQuery.Contains("continuationToken=tok-2", StringComparison.Ordinal))
				return FakeBoardServer.Json(BoardSamples.AzureProjectsPage2);
			var first = FakeBoardServer.Json(BoardSamples.AzureProjectsPage1);
			first.Headers.Add("x-ms-continuationtoken", "tok-2");
			return first;
		});

		var projects = await provider.GetProjectsAsync(Credentials);

		Assert.Equal(["Bassline Web", "Quorum", "Tecton"], projects.Select(p => p.Name));
		Assert.Equal(2, server.Requests.Count);
	}

	[Fact]
	public async Task Details_are_read_in_batches_of_200_ids()
	{
		var (provider, server) = Create();
		WithItems(server, Enumerable.Range(1, 450));

		var items = await provider.GetWorkItemsAsync(Credentials, Link, null);

		Assert.Equal(450, items.Count);
		var batches = server.To("/workitemsbatch").Select(r => JsonDocument.Parse(r.Body).RootElement.GetProperty("ids").GetArrayLength()).ToList();
		Assert.Equal([200, 200, 50], batches);
		Assert.All(server.To("/workitemsbatch"), r => Assert.Contains("\"errorPolicy\":\"omit\"", r.Body, StringComparison.Ordinal));
	}

	[Fact]
	public async Task Without_ids_no_details_are_requested()
	{
		var (provider, server) = Create();
		WithItems(server, []);

		Assert.Empty(await provider.GetWorkItemsAsync(Credentials, Link, null));
		Assert.Empty(server.To("/workitemsbatch"));
	}

	[Fact]
	public async Task A_task_is_mapped_with_assignee_sprint_dates_and_hours()
	{
		var (provider, server) = Create();
		WithItems(server, [101, 102]);

		var items = await provider.GetWorkItemsAsync(Credentials, Link, null);

		var task = items.Single(i => i.ExternalId == "101");
		Assert.Equal("Implementar login", task.Title);
		Assert.Equal("Task", task.Type);
		Assert.Equal("Active", task.State);
		Assert.Equal(StateCategory.InProgress, task.StateCategory);
		Assert.Equal("d5f1a1d6-7a0e-4c5c-9a54-3c8a0e9b3f10", task.AssigneeId);
		Assert.Equal("ana@bassline.test", task.AssigneeEmail);
		Assert.Equal("Ana Gómez", task.AssigneeName);
		Assert.Equal("Sprint 12", task.SprintName);
		Assert.Equal(new DateOnly(2026, 12, 7), task.SprintStart);
		Assert.Equal(new DateOnly(2026, 12, 18), task.SprintEnd);
		Assert.Equal(8m, task.OriginalEstimateHours);
		Assert.Equal(5m, task.RemainingHours);
		Assert.Equal(3m, task.CompletedHours);
		Assert.Equal("2", task.Priority);
		Assert.Equal("100", task.ParentExternalId);
		Assert.Equal("https://dev.azure.com/bassline/Quorum/_workitems/edit/101", task.Url);
		Assert.Null(task.ClosedAt);

		var bug = items.Single(i => i.ExternalId == "102");
		Assert.Equal(StateCategory.Done, bug.StateCategory);
		Assert.Equal(new DateTimeOffset(2026, 12, 3, 10, 0, 0, TimeSpan.Zero), bug.ClosedAt);
		Assert.Equal(3m, bug.StoryPoints);
		Assert.Equal(new DateOnly(2026, 11, 23), bug.SprintStart);
	}

	[Fact]
	public async Task The_wiql_filters_project_types_area_and_changed_date()
	{
		var (provider, server) = Create();
		WithItems(server, []);
		var since = new DateTimeOffset(2026, 12, 9, 14, 30, 12, TimeSpan.Zero);

		await provider.GetWorkItemsAsync(Credentials, Link with { Filter = "Quorum\\O'Brien" }, since);

		var wiql = server.To("/wiql").Single();
		Assert.Contains("timePrecision=true", wiql.PathAndQuery, StringComparison.Ordinal);
		var query = JsonDocument.Parse(wiql.Body).RootElement.GetProperty("query").GetString()!;
		Assert.Contains("[System.TeamProject] = @project", query, StringComparison.Ordinal);
		Assert.Contains("'Task', 'Bug', 'User Story', 'Product Backlog Item'", query, StringComparison.Ordinal);
		Assert.Contains("[System.AreaPath] UNDER 'Quorum\\O''Brien'", query, StringComparison.Ordinal);
		Assert.Contains("[System.ChangedDate] >= '2026-12-09T14:30:12Z'", query, StringComparison.Ordinal);
		Assert.Contains("@Today - 30", query, StringComparison.Ordinal);
	}

	[Fact]
	public async Task The_scope_returns_the_ids_of_the_wiql()
	{
		var (provider, server) = Create();
		WithItems(server, [5, 6, 7]);

		var ids = await provider.GetScopeIdsAsync(Credentials, Link);

		Assert.Equal(["5", "6", "7"], ids.Order());
		Assert.DoesNotContain("ChangedDate] >= '", JsonDocument.Parse(server.To("/wiql").Single().Body).RootElement.GetProperty("query").GetString(), StringComparison.Ordinal);
	}

	[Fact]
	public void Node_paths_become_iteration_paths()
	{
		Assert.Equal("Quorum\\Sprint 12", AzureDevOpsBoardProvider.IterationPathFromNodePath("\\Quorum\\Iteration\\Sprint 12"));
		Assert.Equal("Quorum\\Release 1\\Sprint 1", AzureDevOpsBoardProvider.IterationPathFromNodePath("\\Quorum\\Iteration\\Release 1\\Sprint 1"));
		Assert.Equal("Quorum", AzureDevOpsBoardProvider.IterationPathFromNodePath("\\Quorum\\Iteration"));
	}

	[Theory]
	[InlineData(HttpStatusCode.Unauthorized, BoardErrorKind.Authentication)]
	[InlineData(HttpStatusCode.Forbidden, BoardErrorKind.Authentication)]
	[InlineData(HttpStatusCode.NotFound, BoardErrorKind.NotFound)]
	[InlineData(HttpStatusCode.BadRequest, BoardErrorKind.Remote)]
	public async Task Errors_are_classified_and_do_not_leak_the_token(HttpStatusCode status, BoardErrorKind kind)
	{
		var (provider, server) = Create();
		server.On(HttpMethod.Get, $"{Org}/_apis/projects", _ => FakeBoardServer.Json("""{"$id":"1","message":"TF400813: The user is not authorized to access this resource.","typeKey":"UnauthorizedRequestException","errorCode":0}""", status));

		var ex = await Assert.ThrowsAsync<BoardProviderException>(() => provider.GetProjectsAsync(Credentials));

		Assert.Equal(kind, ex.Kind);
		Assert.DoesNotContain("pat-secreto", ex.Message, StringComparison.Ordinal);
	}

	[Fact]
	public async Task A_sign_in_page_instead_of_json_is_an_authentication_error()
	{
		var (provider, server) = Create();
		server.On(HttpMethod.Get, $"{Org}/_apis/projects", _ => new HttpResponseMessage(HttpStatusCode.NonAuthoritativeInformation)
		{
			Content = new StringContent("<html><body>Sign in</body></html>", Encoding.UTF8, "text/html"),
		});

		var ex = await Assert.ThrowsAsync<BoardProviderException>(() => provider.GetProjectsAsync(Credentials));
		Assert.Equal(BoardErrorKind.Authentication, ex.Kind);
	}

	[Fact]
	public async Task Publishing_adds_completed_and_subtracts_remaining_with_json_patch()
	{
		var (provider, server) = Create();
		server.OnJson(HttpMethod.Get, $"{Org}/_apis/wit/workitems/101", BoardSamples.AzureHours(7, 3m, 5m));
		server.OnJson(HttpMethod.Patch, $"{Org}/_apis/wit/workitems/101", BoardSamples.AzureHours(8, 5.5m, 2.5m));

		var result = await provider.PushWorklogAsync(Credentials, new WorklogPush("101", "101", new DateOnly(2026, 12, 9), 2.5m, "Login"));

		Assert.Equal(2.5m, result.RemainingSubtracted);
		Assert.Null(result.WorklogId);
		var patch = server.Requests.Single(r => r.Method == HttpMethod.Patch);
		Assert.Equal("application/json-patch+json", patch.ContentType);
		var ops = JsonDocument.Parse(patch.Body).RootElement.EnumerateArray().ToList();
		Assert.Equal("test", ops[0].GetProperty("op").GetString());
		Assert.Equal(7, ops[0].GetProperty("value").GetInt32());
		Assert.Equal(5.5m, Op(ops, "CompletedWork"));
		Assert.Equal(2.5m, Op(ops, "RemainingWork"));
	}

	[Fact]
	public async Task Remaining_never_goes_below_zero()
	{
		var (provider, server) = Create();
		server.OnJson(HttpMethod.Get, $"{Org}/_apis/wit/workitems/101", BoardSamples.AzureHours(3, 10m, 1m));
		server.OnJson(HttpMethod.Patch, $"{Org}/_apis/wit/workitems/101", "{}");

		var result = await provider.PushWorklogAsync(Credentials, new WorklogPush("101", "101", new DateOnly(2026, 12, 9), 4m, null));

		Assert.Equal(1m, result.RemainingSubtracted);
		var ops = JsonDocument.Parse(server.Requests.Single(r => r.Method == HttpMethod.Patch).Body).RootElement.EnumerateArray().ToList();
		Assert.Equal(14m, Op(ops, "CompletedWork"));
		Assert.Equal(0m, Op(ops, "RemainingWork"));
	}

	[Fact]
	public async Task Without_remaining_work_only_completed_is_patched()
	{
		var (provider, server) = Create();
		server.OnJson(HttpMethod.Get, $"{Org}/_apis/wit/workitems/101", BoardSamples.AzureHours(3, null, null));
		server.OnJson(HttpMethod.Patch, $"{Org}/_apis/wit/workitems/101", "{}");

		var result = await provider.PushWorklogAsync(Credentials, new WorklogPush("101", "101", new DateOnly(2026, 12, 9), 2m, null));

		Assert.Equal(0m, result.RemainingSubtracted);
		var ops = JsonDocument.Parse(server.Requests.Single(r => r.Method == HttpMethod.Patch).Body).RootElement.EnumerateArray().ToList();
		Assert.Equal(2m, Op(ops, "CompletedWork"));
		Assert.Null(Op(ops, "RemainingWork"));
	}

	[Fact]
	public async Task Updating_an_entry_applies_only_the_difference_and_restores_the_previous_remaining()
	{
		var (provider, server) = Create();
		// It had published 2 h (2 subtracted from remaining): completed 5, remaining 3. Now the entry says 3 h.
		server.OnJson(HttpMethod.Get, $"{Org}/_apis/wit/workitems/101", BoardSamples.AzureHours(9, 5m, 3m));
		server.OnJson(HttpMethod.Patch, $"{Org}/_apis/wit/workitems/101", "{}");

		var result = await provider.PushWorklogAsync(Credentials, new WorklogPush("101", "101", new DateOnly(2026, 12, 9), 3m, null, null, 2m, 2m));

		Assert.Equal(3m, result.RemainingSubtracted);
		var ops = JsonDocument.Parse(server.Requests.Single(r => r.Method == HttpMethod.Patch).Body).RootElement.EnumerateArray().ToList();
		Assert.Equal(6m, Op(ops, "CompletedWork"));
		Assert.Equal(2m, Op(ops, "RemainingWork"));
	}

	[Fact]
	public async Task A_revision_conflict_reads_the_item_again()
	{
		var (provider, server) = Create();
		var reads = 0;
		server.On(HttpMethod.Get, $"{Org}/_apis/wit/workitems/101", _ => FakeBoardServer.Json(BoardSamples.AzureHours(++reads == 1 ? 7 : 8, 3m, 5m)));
		var patches = 0;
		server.On(HttpMethod.Patch, $"{Org}/_apis/wit/workitems/101", _ => ++patches == 1
			? FakeBoardServer.Json("""{"message":"TF26071: This work item has been changed by someone else since you opened it."}""", HttpStatusCode.PreconditionFailed)
			: FakeBoardServer.Json("{}"));

		await provider.PushWorklogAsync(Credentials, new WorklogPush("101", "101", new DateOnly(2026, 12, 9), 1m, null));

		Assert.Equal(2, patches);
		var last = JsonDocument.Parse(server.Requests.Last(r => r.Method == HttpMethod.Patch).Body).RootElement.EnumerateArray().First();
		Assert.Equal(8, last.GetProperty("value").GetInt32());
	}

	[Fact]
	public async Task Withdrawing_subtracts_completed_and_gives_back_remaining()
	{
		var (provider, server) = Create();
		server.OnJson(HttpMethod.Get, $"{Org}/_apis/wit/workitems/101", BoardSamples.AzureHours(4, 1m, 0m));
		server.OnJson(HttpMethod.Patch, $"{Org}/_apis/wit/workitems/101", "{}");

		await provider.RemoveWorklogAsync(Credentials, new WorklogRemoval("101", "101", null, 2.5m, 1.5m));

		var ops = JsonDocument.Parse(server.Requests.Single(r => r.Method == HttpMethod.Patch).Body).RootElement.EnumerateArray().ToList();
		Assert.Equal(0m, Op(ops, "CompletedWork"));
		Assert.Equal(1.5m, Op(ops, "RemainingWork"));
	}

	private static decimal? Op(List<JsonElement> ops, string field) => ops
		.Where(o => o.GetProperty("path").GetString()!.EndsWith(field, StringComparison.Ordinal))
		.Select(o => (decimal?)o.GetProperty("value").GetDecimal())
		.FirstOrDefault();
}
