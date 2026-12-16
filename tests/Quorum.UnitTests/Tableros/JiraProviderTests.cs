using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Quorum.Model.Tableros;
using Quorum.Services.Tableros.Providers;

namespace Quorum.UnitTests.Tableros;

public class JiraProviderTests
{
	private static readonly BoardCredentials Credentials = new(BoardProvider.Jira, "https://bassline.atlassian.net", "integracion@bassline.test", "api-token-secreto");
	private static readonly BoardLinkScope Link = new("10000", "Quorum", "labels = horas", 30);

	private static (JiraBoardProvider Provider, FakeBoardServer Server) Create()
	{
		var server = new FakeBoardServer();
		return (new JiraBoardProvider(server.Factory(), NullLogger<JiraBoardProvider>.Instance), server);
	}

	[Fact]
	public async Task The_test_uses_basic_auth_with_email_and_token()
	{
		var (provider, server) = Create();
		server.OnJson(HttpMethod.Get, "/rest/api/3/myself", BoardSamples.JiraMyself);
		server.OnJson(HttpMethod.Get, "/rest/api/3/project/search", BoardSamples.JiraProjects);

		var result = await provider.TestConnectionAsync(Credentials);

		Assert.Equal("Integración Quorum", result.AccountName);
		Assert.Equal(2, result.ProjectCount);
		var expected = "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("integracion@bassline.test:api-token-secreto"));
		Assert.All(server.Requests, r => Assert.Equal(expected, r.Authorization));
	}

	[Fact]
	public async Task Projects_bring_id_key_and_name()
	{
		var (provider, server) = Create();
		server.OnJson(HttpMethod.Get, "/rest/api/3/project/search", BoardSamples.JiraProjects);

		var projects = await provider.GetProjectsAsync(Credentials);

		Assert.Contains(projects, p => p is { Id: "10000", Key: "QRM", Name: "Quorum" });
		Assert.Equal(2, projects.Count);
	}

	[Fact]
	public async Task The_search_follows_next_page_token_until_the_last_page()
	{
		var (provider, server) = Create();
		server.On(HttpMethod.Post, "/rest/api/3/search/jql", r =>
		{
			var body = JsonDocument.Parse(r.Body).RootElement;
			var token = body.TryGetProperty("nextPageToken", out var t) ? t.GetString() : null;
			return token switch
			{
				null => FakeBoardServer.Json(BoardSamples.JiraSearchPage([BoardSamples.JiraIssueFull, BoardSamples.JiraIssue(10002)], "CAEaAggD")),
				"CAEaAggD" => FakeBoardServer.Json(BoardSamples.JiraSearchPage([BoardSamples.JiraIssue(10003)], "CAEaAggE")),
				"CAEaAggE" => FakeBoardServer.Json(BoardSamples.JiraSearchPage([BoardSamples.JiraIssue(10004, "done", "Listo")], null)),
				_ => FakeBoardServer.Json("{}", HttpStatusCode.BadRequest),
			};
		});

		var items = await provider.GetWorkItemsAsync(Credentials, Link, null);

		Assert.Equal(["10001", "10002", "10003", "10004"], items.Select(i => i.ExternalId));
		Assert.Equal(3, server.To("/search/jql").Count());
		var first = JsonDocument.Parse(server.To("/search/jql").First().Body).RootElement;
		Assert.Equal(100, first.GetProperty("maxResults").GetInt32());
		var fields = first.GetProperty("fields").EnumerateArray().Select(f => f.GetString()).ToList();
		Assert.Contains("customfield_10020", fields);
		Assert.Contains("customfield_10016", fields);
		Assert.Contains("timetracking", fields);
		var done = items.Single(i => i.ExternalId == "10004");
		Assert.Equal(StateCategory.Done, done.StateCategory);
		Assert.Equal(new DateTimeOffset(2026, 12, 2, 10, 0, 0, TimeSpan.Zero), done.ClosedAt);
	}

	[Fact]
	public async Task A_repeated_token_does_not_loop_forever()
	{
		var (provider, server) = Create();
		server.OnJson(HttpMethod.Post, "/rest/api/3/search/jql", BoardSamples.JiraSearchPage([BoardSamples.JiraIssue(10002)], "siempre-el-mismo"));

		var items = await provider.GetWorkItemsAsync(Credentials, Link, null);

		Assert.Equal(2, server.To("/search/jql").Count());
		Assert.Equal(2, items.Count);
	}

	[Fact]
	public async Task An_issue_is_mapped_with_active_sprint_time_tracking_and_story_points()
	{
		var (provider, server) = Create();
		server.OnJson(HttpMethod.Post, "/rest/api/3/search/jql", BoardSamples.JiraSearchPage([BoardSamples.JiraIssueFull], null));

		var issue = (await provider.GetWorkItemsAsync(Credentials, Link, null)).Single();

		Assert.Equal("QRM-1", issue.ExternalKey);
		Assert.Equal("https://bassline.atlassian.net/browse/QRM-1", issue.Url);
		Assert.Equal("Pantalla de horas", issue.Title);
		Assert.Equal("Historia", issue.Type);
		Assert.Equal("En curso", issue.State);
		Assert.Equal(StateCategory.InProgress, issue.StateCategory);
		Assert.Equal("712020:aa11", issue.AssigneeId);
		Assert.Equal("ana@bassline.test", issue.AssigneeEmail);
		Assert.Equal("QRM Sprint 5", issue.SprintName);
		Assert.Equal(new DateOnly(2026, 12, 7), issue.SprintStart);
		Assert.Equal(new DateOnly(2026, 12, 18), issue.SprintEnd);
		Assert.Equal(8m, issue.OriginalEstimateHours);
		Assert.Equal(4m, issue.RemainingHours);
		Assert.Equal(4m, issue.CompletedHours);
		Assert.Equal(5m, issue.StoryPoints);
		Assert.Equal("Medium", issue.Priority);
		Assert.Equal("10000", issue.ParentExternalId);
		Assert.Equal(new DateTimeOffset(2026, 12, 9, 14, 20, 31, TimeSpan.Zero), issue.ChangedAt);
	}

	[Fact]
	public async Task Custom_fields_of_the_connection_are_used()
	{
		var (provider, server) = Create();
		server.OnJson(HttpMethod.Post, "/rest/api/3/search/jql", BoardSamples.JiraSearchPage([], null));

		await provider.GetWorkItemsAsync(Credentials with { SprintField = "customfield_10100", StoryPointsField = "customfield_10200" }, Link, null);

		var fields = JsonDocument.Parse(server.To("/search/jql").Single().Body).RootElement.GetProperty("fields").EnumerateArray().Select(f => f.GetString()).ToList();
		Assert.Contains("customfield_10100", fields);
		Assert.Contains("customfield_10200", fields);
		Assert.DoesNotContain("customfield_10020", fields);
	}

	[Fact]
	public void The_jql_has_project_scope_extra_filter_and_incremental_cut()
	{
		var jql = JiraBoardProvider.BuildJql(Link, new DateTimeOffset(2026, 12, 9, 14, 0, 0, TimeSpan.Zero));

		Assert.StartsWith("project = 10000 AND (statusCategory != Done OR updated >= -30d)", jql, StringComparison.Ordinal);
		Assert.Contains("AND (labels = horas)", jql, StringComparison.Ordinal);
		// One day of overlap: JQL dates are read in the time zone of the token user.
		Assert.Contains("updated >= \"2026/12/08 14:00\"", jql, StringComparison.Ordinal);
		Assert.EndsWith("ORDER BY updated ASC", jql, StringComparison.Ordinal);
		Assert.StartsWith("project = \"QRM\"", JiraBoardProvider.BuildJql(Link with { ExternalProjectId = "QRM" }, null), StringComparison.Ordinal);
	}

	[Fact]
	public async Task A_worklog_is_created_with_started_seconds_and_adf_comment()
	{
		var (provider, server) = Create();
		server.OnJson(HttpMethod.Post, "/rest/api/3/issue/QRM-1/worklog", BoardSamples.JiraWorklogCreated);

		var result = await provider.PushWorklogAsync(Credentials, new WorklogPush("10001", "QRM-1", new DateOnly(2026, 12, 9), 2.5m, "Revisión del login"));

		Assert.Equal("100028", result.WorklogId);
		var request = server.Requests.Single();
		Assert.Contains("adjustEstimate=auto", request.PathAndQuery, StringComparison.Ordinal);
		var body = JsonDocument.Parse(request.Body).RootElement;
		Assert.Equal("2026-12-09T09:00:00.000+0000", body.GetProperty("started").GetString());
		Assert.Equal(9000, body.GetProperty("timeSpentSeconds").GetInt32());
		var comment = body.GetProperty("comment");
		Assert.Equal("doc", comment.GetProperty("type").GetString());
		Assert.Equal(1, comment.GetProperty("version").GetInt32());
		Assert.Equal("Revisión del login", comment.GetProperty("content")[0].GetProperty("content")[0].GetProperty("text").GetString());
	}

	[Fact]
	public async Task An_existing_worklog_is_updated_and_recreated_if_it_was_deleted_on_jira()
	{
		var (provider, server) = Create();
		server.OnJson(HttpMethod.Put, "/rest/api/3/issue/QRM-1/worklog/100028", BoardSamples.JiraWorklogCreated);
		var updated = await provider.PushWorklogAsync(Credentials, new WorklogPush("10001", "QRM-1", new DateOnly(2026, 12, 9), 3m, null, "100028", 2.5m));
		Assert.Equal("100028", updated.WorklogId);
		Assert.False(JsonDocument.Parse(server.Requests.Single().Body).RootElement.TryGetProperty("comment", out _));

		var (provider2, server2) = Create();
		server2.OnJson(HttpMethod.Post, "/rest/api/3/issue/QRM-1/worklog", BoardSamples.JiraWorklogCreated.Replace("100028", "100029", StringComparison.Ordinal));
		var recreated = await provider2.PushWorklogAsync(Credentials, new WorklogPush("10001", "QRM-1", new DateOnly(2026, 12, 9), 3m, null, "100028", 2.5m));
		Assert.Equal("100029", recreated.WorklogId);
		Assert.Equal([HttpMethod.Put, HttpMethod.Post], server2.Requests.Select(r => r.Method));
	}

	[Fact]
	public async Task Withdrawing_deletes_the_worklog_and_tolerates_it_being_gone()
	{
		var (provider, server) = Create();
		server.On(HttpMethod.Delete, "/rest/api/3/issue/QRM-1/worklog/100028", _ => new HttpResponseMessage(HttpStatusCode.NoContent));
		await provider.RemoveWorklogAsync(Credentials, new WorklogRemoval("10001", "QRM-1", "100028", 2.5m, 0));
		Assert.Contains("adjustEstimate=auto", server.Requests.Single().PathAndQuery, StringComparison.Ordinal);

		var (provider2, _) = Create();
		await provider2.RemoveWorklogAsync(Credentials, new WorklogRemoval("10001", "QRM-1", "999", 1m, 0));
	}
}
