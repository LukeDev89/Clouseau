using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using Quorum.Contracts.Boards;
using Quorum.Testing;

namespace Quorum.IntegrationTests.Boards;

/// <summary>Board samples (shape of the real Azure DevOps 7.1 and Jira Cloud v3 APIs) and helpers of the Boards integration tests.</summary>
public static class BoardTestKit
{
	public const string AzurePat = "pat-integracion-secreto";
	public const string JiraToken = "jira-token-secreto";
	public const string AzureProjectId = "6ce954b1-ce1f-45d1-b94d-e6bf2464ba2c";
	public const string AnaAzureId = "d5f1a1d6-7a0e-4c5c-9a54-3c8a0e9b3f10";
	public const string AnaJiraId = "712020:aa11";

	/// <summary>Team that owns the connections of the Boards tests (created by <see cref="Infrastructure.ApiFixture"/>; the administrator configures every team).</summary>
	public static readonly Guid TeamId = Guid.CreateVersion7();

	public static async Task<BoardConnectionDto> CreateConnectionAsync(HttpClient admin, SaveBoardConnectionRequest request)
	{
		var response = await admin.PostAsJsonAsync("/api/boards/connections", request);
		Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
		return (await response.Content.ReadFromJsonAsync<BoardConnectionDto>())!;
	}

	public static SaveBoardConnectionRequest Azure(FakeBoardHost host, string org) => new()
	{
		TeamId = TeamId,
		Name = TestData.Unique("Azure"),
		Provider = BoardProviders.AzureDevOps,
		BaseUrl = $"{host.BaseUrl}/{org}",
		Token = AzurePat,
	};

	public static SaveBoardConnectionRequest Jira(FakeBoardHost host, string site) => new()
	{
		TeamId = TeamId,
		Name = TestData.Unique("Jira"),
		Provider = BoardProviders.Jira,
		BaseUrl = $"{host.BaseUrl}/{site}",
		UserEmail = "integracion@bassline.test",
		Token = JiraToken,
	};

	public static async Task<ProjectBoardLinkDto> LinkAsync(HttpClient admin, Guid connectionId, Guid projectId, string externalId, string? name = null, string? filter = null)
	{
		var response = await admin.PostAsJsonAsync($"/api/boards/connections/{connectionId}/links", new SaveProjectBoardLinkRequest
		{
			ProjectId = projectId, ExternalProjectId = externalId, ExternalProjectName = name, Filter = filter, ImportClosedDays = 30,
		});
		Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
		return (await response.Content.ReadFromJsonAsync<ProjectBoardLinkDto>())!;
	}

	public static async Task<SyncRunDto> SyncAsync(HttpClient client, Guid connectionId)
	{
		var response = await client.PostAsync($"/api/boards/connections/{connectionId}/sync", null);
		Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
		return (await response.Content.ReadFromJsonAsync<SyncRunDto>())!;
	}

	// Azure DevOps ----------------------------------------------------------------------------------------------------------------------------

	/// <summary>Azure DevOps of an organization: projects, WIQL (ids chosen by the test), workitemsbatch built from <paramref name="items"/>, iterations around <paramref name="today"/>.</summary>
	public static void ServeAzure(FakeBoardHost host, string org, DateOnly today, Func<string, IEnumerable<int>> wiqlIds, Func<int, string> items)
	{
		host.OnJson("GET", $"/{org}/_apis/projects",
			$$"""{"count":1,"value":[{"id":"{{AzureProjectId}}","name":"Quorum","state":"wellFormed","revision":411,"visibility":"private"}]}""");
		host.On("POST", $"/{org}/{AzureProjectId}/_apis/wit/wiql", r =>
		{
			var query = JsonDocument.Parse(r.Body).RootElement.GetProperty("query").GetString()!;
			var ids = wiqlIds(query);
			return BoardResponse.Json("""{"queryType":"flat","queryResultType":"workItem","asOf":"2026-12-10T12:00:00Z","workItems":["""
				+ string.Join(",", ids.Select(i => $$"""{"id":{{i}},"url":"https://dev.azure.com/{{org}}/_apis/wit/workItems/{{i}}"}""")) + "]}");
		});
		host.On("POST", $"/{org}/{AzureProjectId}/_apis/wit/workitemsbatch", r =>
		{
			var ids = JsonDocument.Parse(r.Body).RootElement.GetProperty("ids").EnumerateArray().Select(e => e.GetInt32()).ToList();
			return BoardResponse.Json($$"""{"count":{{ids.Count}},"value":[{{string.Join(",", ids.Select(items))}}]}""");
		});
		var start = today.AddDays(-3).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
		var end = today.AddDays(7).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
		host.OnJson("GET", $"/{org}/{AzureProjectId}/_apis/wit/classificationnodes/Iterations", $$$"""
			{"id":1,"name":"Quorum","structureType":"iteration","hasChildren":true,"path":"\\Quorum\\Iteration",
			 "children":[{"id":3,"name":"Sprint 12","structureType":"iteration","hasChildren":false,"path":"\\Quorum\\Iteration\\Sprint 12",
			   "attributes":{"startDate":"{{{start}}}T00:00:00Z","finishDate":"{{{end}}}T00:00:00Z","timeFrame":"current"}}]}
			""");
	}

	/// <summary>A work item of Azure DevOps as workitemsbatch returns it.</summary>
	public static string AzureItem(int id, string title, string state = "Active", string type = "Task", string? assigneeId = AnaAzureId,
		string assigneeEmail = "ana@bassline.test", string changed = "2026-12-09T14:30:12.45Z", string iteration = "Quorum\\\\Sprint 12",
		decimal remaining = 5m, decimal completed = 3m)
	{
		var assigned = assigneeId is null
			? string.Empty
			: "\"System.AssignedTo\":{\"displayName\":\"Ana Gómez\",\"id\":\"" + assigneeId + "\",\"uniqueName\":\"" + assigneeEmail + "\",\"descriptor\":\"aad.ZDVm\"},";
		var closed = state is "Closed" or "Done" ? $"\"Microsoft.VSTS.Common.ClosedDate\":\"{changed}\"," : string.Empty;
		return $$"""
			{"id":{{id}},"rev":4,"fields":{"System.Id":{{id}},"System.IterationPath":"{{iteration}}","System.WorkItemType":"{{type}}","System.State":"{{state}}",
			 "System.Title":"{{title}}",{{assigned}}{{closed}}"System.ChangedDate":"{{changed}}",
			 "Microsoft.VSTS.Scheduling.OriginalEstimate":8.0,"Microsoft.VSTS.Scheduling.RemainingWork":{{remaining.ToString(CultureInfo.InvariantCulture)}},
			 "Microsoft.VSTS.Scheduling.CompletedWork":{{completed.ToString(CultureInfo.InvariantCulture)}},"Microsoft.VSTS.Common.Priority":2},
			 "url":"https://dev.azure.com/x/_apis/wit/workItems/{{id}}"}
			""";
	}

	// Jira -------------------------------------------------------------------------------------------------------------------------------------

	public static string JiraIssue(int id, string summary, string category = "indeterminate", string? accountId = AnaJiraId, string updated = "2026-12-09T11:20:31.000-0300",
		DateOnly? sprintStart = null, DateOnly? sprintEnd = null)
	{
		var assignee = accountId is null ? "null" : $$"""{"accountId":"{{accountId}}","displayName":"Ana Gómez","active":true,"accountType":"atlassian"}""";
		var sprint = sprintStart is { } s && sprintEnd is { } e
			? $$"""[{"id":12,"name":"QRM Sprint 5","state":"active","boardId":1,"startDate":"{{s:yyyy-MM-dd}}T13:00:00.000Z","endDate":"{{e:yyyy-MM-dd}}T13:00:00.000Z"}]"""
			: "null";
		var resolution = category == "done" ? $"\"{updated}\"" : "null";
		return $$$"""
			{"id":"{{{id}}}","self":"https://x.atlassian.net/rest/api/3/issue/{{{id}}}","key":"QRM-{{{id - 10000}}}",
			 "fields":{"summary":"{{{summary}}}","issuetype":{"id":"10001","name":"Historia","subtask":false},
			  "status":{"name":"En curso","id":"3","statusCategory":{"id":4,"key":"{{{category}}}","colorName":"yellow","name":"En curso"}},
			  "assignee":{{{assignee}}},
			  "timetracking":{"originalEstimate":"1d","remainingEstimate":"4h","timeSpent":"4h","originalEstimateSeconds":28800,"remainingEstimateSeconds":14400,"timeSpentSeconds":14400},
			  "customfield_10020":{{{sprint}}},"customfield_10016":5.0,"priority":{"name":"Medium","id":"3"},"parent":{"id":"10000","key":"QRM-0"},
			  "updated":"{{{updated}}}","resolutiondate":{{{resolution}}}}}
			""";
	}

	public static string JiraPage(IEnumerable<string> issues, string? next) =>
		"""{"issues":[""" + string.Join(",", issues) + "]" + (next is null ? ""","isLast":true}""" : ",\"nextPageToken\":\"" + next + "\",\"isLast\":false}");
}
