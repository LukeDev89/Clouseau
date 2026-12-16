using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Quorum.Model.Tableros;

namespace Quorum.Services.Tableros.Providers;

/// <summary>
/// Jira Cloud (https://{site}.atlassian.net). Basic auth with email:apiToken. Items: POST /rest/api/3/search/jql paged by nextPageToken. Sprint
/// and story points from configurable custom fields (customfield_10020 and customfield_10016 by default). Hours: worklogs with adjustEstimate=auto.
/// </summary>
public sealed class JiraBoardProvider(IHttpClientFactory httpClients, ILogger<JiraBoardProvider> logger)
	: BoardHttpProvider(httpClients, BoardHttpClients.Jira, logger), IBoardProvider
{
	public const string DefaultSprintField = "customfield_10020";
	public const string DefaultStoryPointsField = "customfield_10016";
	public const int PageSize = 100;

	/// <summary>Overlap of the incremental query: JQL dates are read in the time zone of the token user.</summary>
	public static readonly TimeSpan IncrementalOverlap = TimeSpan.FromDays(1);

	public BoardProvider Provider => BoardProvider.Jira;

	protected override AuthenticationHeaderValue Authorization(BoardCredentials credentials) => Basic(credentials.UserEmail ?? string.Empty, credentials.Token);

	public async Task<BoardTestResult> TestConnectionAsync(BoardCredentials credentials, CancellationToken cancellationToken = default)
	{
		string? account;
		using (var me = await SendAsync(credentials, HttpMethod.Get, $"{NormalizeBaseUrl(credentials.BaseUrl)}/rest/api/3/myself", null, cancellationToken))
			account = me is null ? null : Str(me.RootElement, "displayName") ?? Str(me.RootElement, "emailAddress");
		var projects = await GetProjectsAsync(credentials, cancellationToken);
		return new BoardTestResult(account, projects.Count);
	}

	public async Task<IReadOnlyList<RemoteProject>> GetProjectsAsync(BoardCredentials credentials, CancellationToken cancellationToken = default)
	{
		var baseUrl = NormalizeBaseUrl(credentials.BaseUrl);
		var result = new List<RemoteProject>();
		var startAt = 0;
		while (true)
		{
			using var doc = await SendAsync(credentials, HttpMethod.Get, $"{baseUrl}/rest/api/3/project/search?startAt={startAt}&maxResults=50&orderBy=name", null, cancellationToken);
			if (doc is null || Prop(doc.RootElement, "values") is not { ValueKind: JsonValueKind.Array } values)
				break;
			var count = 0;
			foreach (var p in values.EnumerateArray())
			{
				count++;
				if (Str(p, "id") is { } id)
					result.Add(new RemoteProject(id, Str(p, "name") ?? id, Str(p, "key")));
			}
			var isLast = Prop(doc.RootElement, "isLast") is { ValueKind: JsonValueKind.True } || count == 0;
			if (isLast)
				break;
			startAt += count;
		}
		return result;
	}

	public async Task<IReadOnlyList<RemoteWorkItem>> GetWorkItemsAsync(BoardCredentials credentials, BoardLinkScope link, DateTimeOffset? changedSince,
		CancellationToken cancellationToken = default)
	{
		var sprintField = string.IsNullOrWhiteSpace(credentials.SprintField) ? DefaultSprintField : credentials.SprintField.Trim();
		var pointsField = string.IsNullOrWhiteSpace(credentials.StoryPointsField) ? DefaultStoryPointsField : credentials.StoryPointsField.Trim();
		string[] fields = ["summary", "status", "issuetype", "assignee", "timetracking", sprintField, pointsField, "priority", "parent", "updated", "resolutiondate"];
		var baseUrl = NormalizeBaseUrl(credentials.BaseUrl);
		var items = new List<RemoteWorkItem>();
		await foreach (var issue in SearchAsync(credentials, BuildJql(link, changedSince), fields, cancellationToken))
		{
			if (Map(issue, baseUrl, sprintField, pointsField) is { } item)
				items.Add(item);
		}
		return items;
	}

	public async Task<IReadOnlySet<string>> GetScopeIdsAsync(BoardCredentials credentials, BoardLinkScope link, CancellationToken cancellationToken = default)
	{
		var ids = new HashSet<string>(StringComparer.Ordinal);
		await foreach (var issue in SearchAsync(credentials, BuildJql(link, null), ["id"], cancellationToken))
		{
			if (Str(issue, "id") is { } id)
				ids.Add(id);
		}
		return ids;
	}

	/// <summary>JQL of the link: the project, open or updated in the last ImportClosedDays, the extra JQL and the incremental cut.</summary>
	internal static string BuildJql(BoardLinkScope link, DateTimeOffset? changedSince)
	{
		var days = Math.Max(0, link.ImportClosedDays);
		var project = link.ExternalProjectId.Trim();
		// Numeric id as a number; a key goes quoted.
		var projectTerm = project.All(char.IsAsciiDigit) ? project : $"\"{project.Replace("\"", string.Empty, StringComparison.Ordinal)}\"";
		var jql = $"project = {projectTerm} AND (statusCategory != Done OR updated >= -{days}d)";
		if (!string.IsNullOrWhiteSpace(link.Filter))
			jql += $" AND ({link.Filter.Trim()})";
		if (changedSince is { } since)
			jql += $" AND updated >= \"{(since - IncrementalOverlap).UtcDateTime.ToString("yyyy/MM/dd HH:mm", CultureInfo.InvariantCulture)}\"";
		return jql + " ORDER BY updated ASC";
	}

	/// <summary>Enhanced search (/rest/api/3/search/jql): follows nextPageToken until the last page.</summary>
	private async IAsyncEnumerable<JsonElement> SearchAsync(BoardCredentials credentials, string jql, string[] fields,
		[System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
	{
		var url = $"{NormalizeBaseUrl(credentials.BaseUrl)}/rest/api/3/search/jql";
		string? token = null;
		var seen = new HashSet<string>(StringComparer.Ordinal);
		do
		{
			var body = token is null
				? (object)new { jql, fields, maxResults = PageSize }
				: new { jql, fields, maxResults = PageSize, nextPageToken = token };
			using var doc = await SendAsync(credentials, HttpMethod.Post, url, JsonContent(body), cancellationToken, idempotent: true);
			if (doc is null)
				yield break;
			if (Prop(doc.RootElement, "issues") is { ValueKind: JsonValueKind.Array } issues)
			{
				foreach (var issue in issues.EnumerateArray())
					yield return issue.Clone();
			}
			var next = Str(doc.RootElement, "nextPageToken");
			var isLast = Prop(doc.RootElement, "isLast") is { ValueKind: JsonValueKind.True };
			// A repeated token would loop forever.
			token = isLast || string.IsNullOrEmpty(next) || !seen.Add(next) ? null : next;
		}
		while (token is not null);
	}

	private static RemoteWorkItem? Map(JsonElement issue, string baseUrl, string sprintField, string pointsField)
	{
		var id = Str(issue, "id");
		if (id is null || Prop(issue, "fields") is not { } f)
			return null;
		var key = Str(issue, "key");
		var status = Prop(f, "status");
		var statusName = status is { } s1 ? Str(s1, "name") : null;
		var categoryKey = status is { } s2 && Prop(s2, "statusCategory") is { } sc ? Str(sc, "key") : null;
		var category = StateCategoryMapper.FromJira(categoryKey, statusName);
		var assignee = Prop(f, "assignee");
		var timetracking = Prop(f, "timetracking");
		var sprint = PickSprint(Prop(f, sprintField));
		var updated = ParseInstant(Str(f, "updated"));
		var resolved = ParseInstant(Str(f, "resolutiondate"));
		return new RemoteWorkItem
		{
			ExternalId = id,
			ExternalKey = key ?? id,
			Url = key is null ? null : $"{baseUrl}/browse/{key}",
			Title = Str(f, "summary") ?? key ?? id,
			Type = Prop(f, "issuetype") is { } t ? Str(t, "name") : null,
			State = statusName,
			StateCategory = category,
			AssigneeId = assignee is { } a1 ? Str(a1, "accountId") : null,
			AssigneeEmail = assignee is { } a2 ? Str(a2, "emailAddress") : null,
			AssigneeName = assignee is { } a3 ? Str(a3, "displayName") : null,
			SprintName = sprint?.Name,
			SprintStart = sprint?.Start,
			SprintEnd = sprint?.End,
			OriginalEstimateHours = Hours(timetracking, "originalEstimateSeconds"),
			RemainingHours = Hours(timetracking, "remainingEstimateSeconds"),
			CompletedHours = Hours(timetracking, "timeSpentSeconds"),
			StoryPoints = Dec(f, pointsField),
			Priority = Prop(f, "priority") is { } p ? Str(p, "name") : null,
			ParentExternalId = Prop(f, "parent") is { } parent ? Str(parent, "id") : null,
			ChangedAt = updated,
			ClosedAt = category == StateCategory.Done ? resolved ?? updated : null,
		};
	}

	private static decimal? Hours(JsonElement? timetracking, string field) =>
		timetracking is { } t && Dec(t, field) is { } seconds ? RoundHours(seconds / 3600m) : null;

	/// <summary>The active sprint of the issue; otherwise the most recent one (by start date).</summary>
	internal static (string Name, DateOnly? Start, DateOnly? End)? PickSprint(JsonElement? sprintValue)
	{
		if (sprintValue is not { ValueKind: JsonValueKind.Array } sprints)
			return null;
		var all = sprints.EnumerateArray()
			.Where(s => s.ValueKind == JsonValueKind.Object)
			.Select(s => (Name: Str(s, "name") ?? string.Empty, State: Str(s, "state"), Start: ParseDay(Str(s, "startDate")), End: ParseDay(Str(s, "endDate"))))
			.ToList();
		if (all.Count == 0)
			return null;
		var chosen = all.FirstOrDefault(s => string.Equals(s.State, "active", StringComparison.OrdinalIgnoreCase));
		if (chosen.Name is null or "")
			chosen = all.OrderByDescending(s => s.Start ?? DateOnly.MinValue).First();
		return (chosen.Name, chosen.Start, chosen.End);
	}

	public async Task<WorklogPushResult> PushWorklogAsync(BoardCredentials credentials, WorklogPush push, CancellationToken cancellationToken = default)
	{
		var issue = Uri.EscapeDataString(push.ExternalKey ?? push.ExternalId);
		var baseUrl = NormalizeBaseUrl(credentials.BaseUrl);
		var body = WorklogBody(push);
		if (!string.IsNullOrEmpty(push.ExistingWorklogId))
		{
			try
			{
				using var updated = await SendAsync(credentials, HttpMethod.Put,
					$"{baseUrl}/rest/api/3/issue/{issue}/worklog/{Uri.EscapeDataString(push.ExistingWorklogId)}?adjustEstimate=auto", JsonContent(body), cancellationToken);
				return new WorklogPushResult(updated is null ? push.ExistingWorklogId : Str(updated.RootElement, "id") ?? push.ExistingWorklogId, 0);
			}
			catch (BoardProviderException ex) when (ex.Kind == BoardErrorKind.NotFound)
			{
				// Somebody deleted it on Jira: it is created again.
			}
		}
		using var created = await SendAsync(credentials, HttpMethod.Post, $"{baseUrl}/rest/api/3/issue/{issue}/worklog?adjustEstimate=auto", JsonContent(body), cancellationToken);
		var id = created is null ? null : Str(created.RootElement, "id");
		return new WorklogPushResult(id ?? throw new BoardProviderException(BoardErrorKind.Remote, "Jira no devolvió el id del worklog."), 0);
	}

	public async Task RemoveWorklogAsync(BoardCredentials credentials, WorklogRemoval removal, CancellationToken cancellationToken = default)
	{
		if (string.IsNullOrEmpty(removal.WorklogId))
			return;
		var issue = Uri.EscapeDataString(removal.ExternalKey ?? removal.ExternalId);
		try
		{
			using var _ = await SendAsync(credentials, HttpMethod.Delete,
				$"{NormalizeBaseUrl(credentials.BaseUrl)}/rest/api/3/issue/{issue}/worklog/{Uri.EscapeDataString(removal.WorklogId)}?adjustEstimate=auto", null, cancellationToken);
		}
		catch (BoardProviderException ex) when (ex.Kind == BoardErrorKind.NotFound)
		{
			// Already gone.
		}
	}

	/// <summary>Worklog body: started at 09:00 UTC of the day, seconds and the comment in Atlassian Document Format.</summary>
	internal static object WorklogBody(WorklogPush push)
	{
		var started = push.Date.ToDateTime(new TimeOnly(9, 0), DateTimeKind.Utc).ToString("yyyy-MM-dd'T'HH:mm:ss.fff'+0000'", CultureInfo.InvariantCulture);
		var seconds = (int)Math.Round(push.Hours * 3600m, MidpointRounding.AwayFromZero);
		if (string.IsNullOrWhiteSpace(push.Comment))
			return new { started, timeSpentSeconds = seconds };
		var comment = new
		{
			type = "doc",
			version = 1,
			content = new object[] { new { type = "paragraph", content = new object[] { new { type = "text", text = push.Comment.Trim() } } } },
		};
		return new { started, timeSpentSeconds = seconds, comment };
	}
}
