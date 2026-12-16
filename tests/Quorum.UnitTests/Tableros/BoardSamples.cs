using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Quorum.UnitTests.Tableros;

/// <summary>Response samples with the shape of the real Azure DevOps (7.1) and Jira Cloud (v3) APIs.</summary>
public static class BoardSamples
{
	public const string AzureProjectsPage1 = """
		{"count":2,"value":[
		 {"id":"6ce954b1-ce1f-45d1-b94d-e6bf2464ba2c","name":"Quorum","url":"https://dev.azure.com/bassline/_apis/projects/6ce954b1-ce1f-45d1-b94d-e6bf2464ba2c","state":"wellFormed","revision":411,"visibility":"private","lastUpdateTime":"2026-11-02T13:15:02.85Z"},
		 {"id":"2a3c55a8-1f42-4f0e-9e4c-0b8f1d3f6a11","name":"Tecton","url":"https://dev.azure.com/bassline/_apis/projects/2a3c55a8-1f42-4f0e-9e4c-0b8f1d3f6a11","state":"wellFormed","revision":97,"visibility":"private","lastUpdateTime":"2026-10-21T09:41:11.3Z"}]}
		""";

	public const string AzureProjectsPage2 = """
		{"count":1,"value":[{"id":"9f1b0c0e-77aa-4a51-8e2e-3d2b0c6c9a01","name":"Bassline Web","state":"wellFormed","revision":12,"visibility":"private"}]}
		""";

	public const string AzureIterations = """
		{"id":1,"identifier":"a1b2c3d4-0000-0000-0000-000000000001","name":"Quorum","structureType":"iteration","hasChildren":true,"path":"\\Quorum\\Iteration",
		 "children":[
		  {"id":2,"identifier":"a1b2c3d4-0000-0000-0000-000000000002","name":"Sprint 11","structureType":"iteration","hasChildren":false,"path":"\\Quorum\\Iteration\\Sprint 11",
		   "attributes":{"startDate":"2026-11-23T00:00:00Z","finishDate":"2026-12-04T00:00:00Z","timeFrame":"past"}},
		  {"id":3,"identifier":"a1b2c3d4-0000-0000-0000-000000000003","name":"Sprint 12","structureType":"iteration","hasChildren":false,"path":"\\Quorum\\Iteration\\Sprint 12",
		   "attributes":{"startDate":"2026-12-07T00:00:00Z","finishDate":"2026-12-18T00:00:00Z","timeFrame":"current"}}]}
		""";

	/// <summary>WIQL answer with the given ids.</summary>
	public static string AzureWiql(IEnumerable<int> ids) =>
		"""{"queryType":"flat","queryResultType":"workItem","asOf":"2026-12-10T12:00:00.13Z","columns":[{"referenceName":"System.Id","name":"ID","url":"https://dev.azure.com/bassline/_apis/wit/fields/System.Id"}],"workItems":["""
		+ string.Join(",", ids.Select(i => $$"""{"id":{{i}},"url":"https://dev.azure.com/bassline/_apis/wit/workItems/{{i}}"}"""))
		+ "]}";

	/// <summary>workitemsbatch answer for the ids of the request body: id 101 is a full sample, the rest are generated.</summary>
	public static string AzureBatchFor(string requestBody)
	{
		using var doc = JsonDocument.Parse(requestBody);
		var ids = doc.RootElement.GetProperty("ids").EnumerateArray().Select(e => e.GetInt32()).ToList();
		var sb = new StringBuilder();
		sb.Append(CultureInfo.InvariantCulture, $$"""{"count":{{ids.Count}},"value":[""");
		sb.Append(string.Join(",", ids.Select(AzureItem)));
		sb.Append("]}");
		return sb.ToString();
	}

	public static string AzureItem(int id) => id switch
	{
		101 => """
			{"id":101,"rev":7,"fields":{"System.Id":101,"System.AreaPath":"Quorum\\Backend","System.TeamProject":"Quorum","System.IterationPath":"Quorum\\Sprint 12",
			 "System.WorkItemType":"Task","System.State":"Active","System.Reason":"Started","System.Title":"Implementar login",
			 "System.AssignedTo":{"displayName":"Ana Gómez","url":"https://spsprodeus27.vssps.visualstudio.com/A1/_apis/Identities/d5f1a1d6-7a0e-4c5c-9a54-3c8a0e9b3f10","_links":{"avatar":{"href":"https://dev.azure.com/bassline/_apis/GraphProfile/MemberAvatars/aad.ZDVm"}},"id":"d5f1a1d6-7a0e-4c5c-9a54-3c8a0e9b3f10","uniqueName":"ana@bassline.test","imageUrl":"https://dev.azure.com/bassline/_api/_common/identityImage?id=d5f1a1d6","descriptor":"aad.ZDVmMWExZDYtN2EwZS03YzVj"},
			 "System.ChangedDate":"2026-12-09T14:30:12.45Z","System.Parent":100,
			 "Microsoft.VSTS.Scheduling.OriginalEstimate":8.0,"Microsoft.VSTS.Scheduling.RemainingWork":5.0,"Microsoft.VSTS.Scheduling.CompletedWork":3.0,
			 "Microsoft.VSTS.Common.Priority":2},"url":"https://dev.azure.com/bassline/_apis/wit/workItems/101"}
			""",
		102 => """
			{"id":102,"rev":12,"fields":{"System.Id":102,"System.IterationPath":"Quorum\\Sprint 11","System.WorkItemType":"Bug","System.State":"Closed",
			 "System.Title":"Corregir exportación","System.ChangedDate":"2026-12-03T10:00:00Z","Microsoft.VSTS.Common.ClosedDate":"2026-12-03T10:00:00Z",
			 "Microsoft.VSTS.Scheduling.StoryPoints":3.0,"Microsoft.VSTS.Common.Priority":1},"url":"https://dev.azure.com/bassline/_apis/wit/workItems/102"}
			""",
		_ => $$"""
			{"id":{{id}},"rev":1,"fields":{"System.Id":{{id}},"System.IterationPath":"Quorum","System.WorkItemType":"User Story","System.State":"New",
			 "System.Title":"Historia {{id}}","System.ChangedDate":"2026-12-01T09:00:00Z"},"url":"https://dev.azure.com/bassline/_apis/wit/workItems/{{id}}"}
			""",
	};

	public static string AzureHours(int rev, decimal? completed, decimal? remaining) =>
		$$"""{"id":101,"rev":{{rev}},"fields":{{{string.Join(",", new[]
		{
			completed is { } c ? $"\"Microsoft.VSTS.Scheduling.CompletedWork\":{c.ToString(CultureInfo.InvariantCulture)}" : null,
			remaining is { } r ? $"\"Microsoft.VSTS.Scheduling.RemainingWork\":{r.ToString(CultureInfo.InvariantCulture)}" : null,
		}.Where(x => x is not null))}}},"url":"https://dev.azure.com/bassline/_apis/wit/workItems/101"}""";

	public const string JiraMyself = """
		{"self":"https://bassline.atlassian.net/rest/api/3/user?accountId=5b10a2844c20165700ede21g","accountId":"5b10a2844c20165700ede21g","accountType":"atlassian",
		 "emailAddress":"integracion@bassline.test","displayName":"Integración Quorum","active":true,"timeZone":"America/Argentina/Buenos_Aires","locale":"es_ES"}
		""";

	public const string JiraProjects = """
		{"self":"https://bassline.atlassian.net/rest/api/3/project/search?maxResults=50&startAt=0","maxResults":50,"startAt":0,"total":2,"isLast":true,
		 "values":[{"expand":"description,lead,issueTypes,url,projectKeys,permissions,insight","self":"https://bassline.atlassian.net/rest/api/3/project/10000","id":"10000","key":"QRM","name":"Quorum","projectTypeKey":"software","simplified":false,"style":"classic","isPrivate":false},
		           {"self":"https://bassline.atlassian.net/rest/api/3/project/10001","id":"10001","key":"TEC","name":"Tecton","projectTypeKey":"software","simplified":true,"style":"next-gen","isPrivate":false}]}
		""";

	public const string JiraIssueFull = """
		{"expand":"renderedFields,names,schema,operations,editmeta,changelog,versionedRepresentations","id":"10001","self":"https://bassline.atlassian.net/rest/api/3/issue/10001","key":"QRM-1",
		 "fields":{"summary":"Pantalla de horas","issuetype":{"self":"https://bassline.atlassian.net/rest/api/3/issuetype/10001","id":"10001","name":"Historia","subtask":false},
		  "status":{"self":"https://bassline.atlassian.net/rest/api/3/status/3","description":"","name":"En curso","id":"3","statusCategory":{"self":"https://bassline.atlassian.net/rest/api/3/statuscategory/4","id":4,"key":"indeterminate","colorName":"yellow","name":"En curso"}},
		  "assignee":{"self":"https://bassline.atlassian.net/rest/api/3/user?accountId=712020:aa11","accountId":"712020:aa11","emailAddress":"ana@bassline.test","displayName":"Ana Gómez","active":true,"timeZone":"America/Argentina/Buenos_Aires","accountType":"atlassian"},
		  "timetracking":{"originalEstimate":"1d","remainingEstimate":"4h","timeSpent":"4h","originalEstimateSeconds":28800,"remainingEstimateSeconds":14400,"timeSpentSeconds":14400},
		  "customfield_10020":[{"id":11,"name":"QRM Sprint 4","state":"closed","boardId":1,"goal":"","startDate":"2026-11-23T13:00:00.000Z","endDate":"2026-12-04T13:00:00.000Z","completeDate":"2026-12-04T15:00:00.000Z"},
		                       {"id":12,"name":"QRM Sprint 5","state":"active","boardId":1,"goal":"Horas","startDate":"2026-12-07T13:00:00.000Z","endDate":"2026-12-18T13:00:00.000Z"}],
		  "customfield_10016":5.0,"priority":{"self":"https://bassline.atlassian.net/rest/api/3/priority/3","iconUrl":"","name":"Medium","id":"3"},
		  "parent":{"id":"10000","key":"QRM-0","fields":{"summary":"Épica horas"}},"updated":"2026-12-09T11:20:31.000-0300","resolutiondate":null}}
		""";

	public static string JiraIssue(int id, string category = "new", string status = "Tareas por hacer")
	{
		var resolution = category == "done" ? "\"2026-12-02T10:00:00.000+0000\"" : "null";
		return $$$"""
			{"id":"{{{id}}}","self":"https://bassline.atlassian.net/rest/api/3/issue/{{{id}}}","key":"QRM-{{{id - 10000}}}",
			 "fields":{"summary":"Issue {{{id}}}","issuetype":{"name":"Tarea"},"status":{"name":"{{{status}}}","statusCategory":{"id":2,"key":"{{{category}}}","name":"x"}},
			  "assignee":null,"timetracking":{},"customfield_10020":null,"priority":{"name":"Low"},"updated":"2026-12-01T09:00:00.000+0000","resolutiondate":{{{resolution}}}}}
			""";
	}

	public static string JiraSearchPage(IEnumerable<string> issues, string? nextPageToken) =>
		"""{"issues":[""" + string.Join(",", issues) + "]" + (nextPageToken is null ? ""","isLast":true}""" : $$""","nextPageToken":"{{nextPageToken}}","isLast":false}""");

	public const string JiraWorklogCreated = """
		{"self":"https://bassline.atlassian.net/rest/api/3/issue/10001/worklog/100028","author":{"accountId":"5b10a2844c20165700ede21g","displayName":"Integración Quorum"},
		 "updateAuthor":{"accountId":"5b10a2844c20165700ede21g"},"created":"2026-12-10T10:00:00.000+0000","updated":"2026-12-10T10:00:00.000+0000",
		 "started":"2026-12-09T09:00:00.000+0000","timeSpent":"2h 30m","timeSpentSeconds":9000,"id":"100028","issueId":"10001"}
		""";
}
