using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Quorum.Model.Tableros;

namespace Quorum.Services.Tableros.Providers;

/// <summary>
/// Azure DevOps Services (https://dev.azure.com/{org}). Basic auth with ":" + PAT. Items: WIQL of the project (and area) for Task, Bug, User Story
/// and Product Backlog Item, then details with workitemsbatch in batches of 200 ids. Sprint dates from the iteration classification nodes.
/// Hours: PATCH (JSON Patch, guarded with the revision) of CompletedWork and RemainingWork.
/// </summary>
public sealed class AzureDevOpsBoardProvider(IHttpClientFactory httpClients, ILogger<AzureDevOpsBoardProvider> logger)
	: BoardHttpProvider(httpClients, BoardHttpClients.AzureDevOps, logger), IBoardProvider
{
	public const string ApiVersion = "7.1";
	public const int BatchSize = 200;

	private const string CompletedWork = "Microsoft.VSTS.Scheduling.CompletedWork";
	private const string RemainingWork = "Microsoft.VSTS.Scheduling.RemainingWork";

	internal static readonly string[] Fields =
	[
		"System.Id", "System.Title", "System.State", "System.WorkItemType", "System.AssignedTo", "System.IterationPath", "System.ChangedDate",
		"System.Parent", "Microsoft.VSTS.Scheduling.OriginalEstimate", RemainingWork, CompletedWork, "Microsoft.VSTS.Scheduling.StoryPoints",
		"Microsoft.VSTS.Scheduling.Effort", "Microsoft.VSTS.Common.Priority", "Microsoft.VSTS.Common.ClosedDate",
	];

	public BoardProvider Provider => BoardProvider.AzureDevOps;

	protected override AuthenticationHeaderValue Authorization(BoardCredentials credentials) => Basic(string.Empty, credentials.Token);

	public async Task<BoardTestResult> TestConnectionAsync(BoardCredentials credentials, CancellationToken cancellationToken = default)
	{
		var projects = await GetProjectsAsync(credentials, cancellationToken);
		var organization = new Uri(NormalizeBaseUrl(credentials.BaseUrl)).AbsolutePath.Trim('/');
		return new BoardTestResult(string.IsNullOrEmpty(organization) ? null : organization, projects.Count);
	}

	public async Task<IReadOnlyList<RemoteProject>> GetProjectsAsync(BoardCredentials credentials, CancellationToken cancellationToken = default)
	{
		var baseUrl = NormalizeBaseUrl(credentials.BaseUrl);
		var result = new List<RemoteProject>();
		string? continuation = null;
		do
		{
			var url = $"{baseUrl}/_apis/projects?$top=500&api-version={ApiVersion}"
				+ (continuation is null ? string.Empty : "&continuationToken=" + Uri.EscapeDataString(continuation));
			string? next = null;
			using var doc = await SendAsync(credentials, HttpMethod.Get, url, null, cancellationToken,
				onResponse: r => next = r.Headers.TryGetValues("x-ms-continuationtoken", out var v) ? v.FirstOrDefault() : null);
			if (doc is not null && Prop(doc.RootElement, "value") is { ValueKind: JsonValueKind.Array } value)
			{
				foreach (var p in value.EnumerateArray())
				{
					if (Str(p, "id") is { } id)
						result.Add(new RemoteProject(id, Str(p, "name") ?? id, null));
				}
			}
			continuation = string.IsNullOrEmpty(next) || next == continuation ? null : next;
		}
		while (continuation is not null);
		return result.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
	}

	public async Task<IReadOnlyList<RemoteWorkItem>> GetWorkItemsAsync(BoardCredentials credentials, BoardLinkScope link, DateTimeOffset? changedSince,
		CancellationToken cancellationToken = default)
	{
		var ids = await QueryIdsAsync(credentials, link, changedSince, cancellationToken);
		if (ids.Count == 0)
			return [];
		var sprints = await GetSprintsAsync(credentials, link, cancellationToken);
		var baseUrl = NormalizeBaseUrl(credentials.BaseUrl);
		var projectSegment = Uri.EscapeDataString(link.ExternalProjectName ?? link.ExternalProjectId);
		var items = new List<RemoteWorkItem>(ids.Count);
		foreach (var batch in ids.Chunk(BatchSize))
		{
			var body = new { ids = batch, fields = Fields, errorPolicy = "omit" };
			using var doc = await SendAsync(credentials, HttpMethod.Post, $"{baseUrl}/{Uri.EscapeDataString(link.ExternalProjectId)}/_apis/wit/workitemsbatch?api-version={ApiVersion}",
				JsonContent(body), cancellationToken, idempotent: true);
			if (doc is null || Prop(doc.RootElement, "value") is not { ValueKind: JsonValueKind.Array } value)
				continue;
			foreach (var element in value.EnumerateArray())
			{
				if (element.ValueKind == JsonValueKind.Object && Map(element, baseUrl, projectSegment, sprints) is { } item)
					items.Add(item);
			}
		}
		return items;
	}

	public async Task<IReadOnlySet<string>> GetScopeIdsAsync(BoardCredentials credentials, BoardLinkScope link, CancellationToken cancellationToken = default)
	{
		var ids = await QueryIdsAsync(credentials, link, null, cancellationToken);
		return ids.Select(i => i.ToString(CultureInfo.InvariantCulture)).ToHashSet(StringComparer.Ordinal);
	}

	/// <summary>WIQL of the link: work item types of the backlog, open or changed in the last ImportClosedDays, under the area, changed since.</summary>
	internal static string BuildWiql(BoardLinkScope link, DateTimeOffset? changedSince)
	{
		var days = Math.Max(0, link.ImportClosedDays);
		var wiql = "SELECT [System.Id] FROM WorkItems WHERE [System.TeamProject] = @project"
			+ " AND [System.WorkItemType] IN ('Task', 'Bug', 'User Story', 'Product Backlog Item')"
			+ $" AND ([System.State] NOT IN ('Closed', 'Done', 'Removed', 'Resolved', 'Completed') OR [System.ChangedDate] >= @Today - {days})";
		if (!string.IsNullOrWhiteSpace(link.Filter))
			wiql += $" AND [System.AreaPath] UNDER '{Escape(link.Filter.Trim())}'";
		if (changedSince is { } since)
			wiql += $" AND [System.ChangedDate] >= '{since.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)}'";
		return wiql + " ORDER BY [System.ChangedDate] ASC";
	}

	private static string Escape(string value) => value.Replace("'", "''", StringComparison.Ordinal);

	private async Task<List<int>> QueryIdsAsync(BoardCredentials credentials, BoardLinkScope link, DateTimeOffset? changedSince, CancellationToken cancellationToken)
	{
		var baseUrl = NormalizeBaseUrl(credentials.BaseUrl);
		var url = $"{baseUrl}/{Uri.EscapeDataString(link.ExternalProjectId)}/_apis/wit/wiql?timePrecision=true&api-version={ApiVersion}";
		using var doc = await SendAsync(credentials, HttpMethod.Post, url, JsonContent(new { query = BuildWiql(link, changedSince) }), cancellationToken, idempotent: true);
		var ids = new List<int>();
		if (doc is not null && Prop(doc.RootElement, "workItems") is { ValueKind: JsonValueKind.Array } items)
		{
			foreach (var wi in items.EnumerateArray())
			{
				if (Prop(wi, "id") is { ValueKind: JsonValueKind.Number } id)
					ids.Add(id.GetInt32());
			}
		}
		return ids;
	}

	/// <summary>Iteration path (as in System.IterationPath) to its dates.</summary>
	private async Task<Dictionary<string, (DateOnly? Start, DateOnly? End)>> GetSprintsAsync(BoardCredentials credentials, BoardLinkScope link, CancellationToken cancellationToken)
	{
		var result = new Dictionary<string, (DateOnly?, DateOnly?)>(StringComparer.OrdinalIgnoreCase);
		try
		{
			var url = $"{NormalizeBaseUrl(credentials.BaseUrl)}/{Uri.EscapeDataString(link.ExternalProjectId)}/_apis/wit/classificationnodes/Iterations?$depth=10&api-version={ApiVersion}";
			using var doc = await SendAsync(credentials, HttpMethod.Get, url, null, cancellationToken);
			if (doc is not null)
				Collect(doc.RootElement, result);
		}
		catch (BoardProviderException ex) when (ex.Kind != BoardErrorKind.Authentication)
		{
			// Without iteration dates the sync still goes on (the sprint name comes from IterationPath).
			logger.LogWarning(ex, "Iterations of {Project} could not be read", link.ExternalProjectId);
		}
		return result;
	}

	private static void Collect(JsonElement node, Dictionary<string, (DateOnly?, DateOnly?)> result)
	{
		if (Str(node, "path") is { } path)
		{
			var attributes = Prop(node, "attributes");
			var start = attributes is { } a ? ParseDay(Str(a, "startDate")) : null;
			var end = attributes is { } b ? ParseDay(Str(b, "finishDate")) : null;
			result[IterationPathFromNodePath(path)] = (start, end);
		}
		if (Prop(node, "children") is { ValueKind: JsonValueKind.Array } children)
		{
			foreach (var child in children.EnumerateArray())
				Collect(child, result);
		}
	}

	/// <summary>"\Project\Iteration\Sprint 1" (classification node) to "Project\Sprint 1" (System.IterationPath).</summary>
	internal static string IterationPathFromNodePath(string nodePath)
	{
		var parts = nodePath.Trim('\\').Split('\\').ToList();
		if (parts.Count >= 2 && string.Equals(parts[1], "Iteration", StringComparison.OrdinalIgnoreCase))
			parts.RemoveAt(1);
		return string.Join('\\', parts);
	}

	private static RemoteWorkItem? Map(JsonElement element, string baseUrl, string projectSegment, Dictionary<string, (DateOnly? Start, DateOnly? End)> sprints)
	{
		var id = Str(element, "id");
		if (id is null || Prop(element, "fields") is not { } f)
			return null;
		var state = Str(f, "System.State");
		var assigned = Prop(f, "System.AssignedTo");
		var iterationPath = Str(f, "System.IterationPath");
		(DateOnly? Start, DateOnly? End) sprint = iterationPath is not null && sprints.TryGetValue(iterationPath, out var dates) ? dates : (null, null);
		var category = StateCategoryMapper.FromAzure(state);
		var closedAt = ParseInstant(Str(f, "Microsoft.VSTS.Common.ClosedDate"));
		var changedAt = ParseInstant(Str(f, "System.ChangedDate"));
		return new RemoteWorkItem
		{
			ExternalId = id,
			ExternalKey = id,
			Url = $"{baseUrl}/{projectSegment}/_workitems/edit/{id}",
			Title = Str(f, "System.Title") ?? $"#{id}",
			Type = Str(f, "System.WorkItemType"),
			State = state,
			StateCategory = category,
			IsRemoved = StateCategoryMapper.IsAzureRemoved(state),
			AssigneeId = assigned is { ValueKind: JsonValueKind.Object } a1 ? Str(a1, "id") : null,
			AssigneeEmail = assigned is { ValueKind: JsonValueKind.Object } a2 ? Str(a2, "uniqueName") : null,
			AssigneeName = assigned is { ValueKind: JsonValueKind.Object } a3 ? Str(a3, "displayName") : assigned?.ToString(),
			// The root iteration (the project itself) is not a sprint.
			SprintName = iterationPath is not null && iterationPath.Contains('\\') ? iterationPath[(iterationPath.LastIndexOf('\\') + 1)..] : null,
			SprintStart = sprint.Start,
			SprintEnd = sprint.End,
			OriginalEstimateHours = Dec(f, "Microsoft.VSTS.Scheduling.OriginalEstimate"),
			RemainingHours = Dec(f, RemainingWork),
			CompletedHours = Dec(f, CompletedWork),
			StoryPoints = Dec(f, "Microsoft.VSTS.Scheduling.StoryPoints") ?? Dec(f, "Microsoft.VSTS.Scheduling.Effort"),
			Priority = Str(f, "Microsoft.VSTS.Common.Priority"),
			ParentExternalId = Str(f, "System.Parent"),
			ChangedAt = changedAt,
			ClosedAt = category == StateCategory.Done ? closedAt ?? changedAt : null,
		};
	}

	public async Task<WorklogPushResult> PushWorklogAsync(BoardCredentials credentials, WorklogPush push, CancellationToken cancellationToken = default)
	{
		// The revision guard ("test /rev") avoids losing a concurrent change; on a conflict the item is read again once.
		var attempt = 0;
		while (true)
		{
			var (rev, completed, remaining) = await ReadHoursAsync(credentials, push.ExternalId, cancellationToken);
			var newCompleted = Math.Max(0, RoundHours((completed ?? 0) - push.PreviousHours + push.Hours));
			var ops = new List<object> { new { op = "test", path = "/rev", value = rev }, new { op = "add", path = "/fields/" + CompletedWork, value = newCompleted } };
			decimal subtracted = 0;
			if (remaining is { } r)
			{
				var restored = r + push.PreviousRemainingSubtracted;
				subtracted = Math.Min(push.Hours, Math.Max(0, restored));
				ops.Add(new { op = "add", path = "/fields/" + RemainingWork, value = RoundHours(restored - subtracted) });
			}
			try
			{
				await PatchAsync(credentials, push.ExternalId, ops, cancellationToken);
				return new WorklogPushResult(null, RoundHours(subtracted));
			}
			catch (BoardProviderException ex) when (attempt == 0 && ex.StatusCode is 409 or 412)
			{
				logger.LogInformation(ex, "Work item {Id} changed while publishing hours; reading it again", push.ExternalId);
			}
			attempt++;
		}
	}

	public async Task RemoveWorklogAsync(BoardCredentials credentials, WorklogRemoval removal, CancellationToken cancellationToken = default)
	{
		var attempt = 0;
		while (true)
		{
			var (rev, completed, remaining) = await ReadHoursAsync(credentials, removal.ExternalId, cancellationToken);
			var ops = new List<object>
			{
				new { op = "test", path = "/rev", value = rev },
				new { op = "add", path = "/fields/" + CompletedWork, value = Math.Max(0, RoundHours((completed ?? 0) - removal.Hours)) },
			};
			if (removal.RemainingSubtracted > 0)
				ops.Add(new { op = "add", path = "/fields/" + RemainingWork, value = RoundHours((remaining ?? 0) + removal.RemainingSubtracted) });
			try
			{
				await PatchAsync(credentials, removal.ExternalId, ops, cancellationToken);
				return;
			}
			catch (BoardProviderException ex) when (attempt == 0 && ex.StatusCode is 409 or 412)
			{
				logger.LogInformation(ex, "Work item {Id} changed while withdrawing hours; reading it again", removal.ExternalId);
			}
			attempt++;
		}
	}

	private async Task<(int Rev, decimal? Completed, decimal? Remaining)> ReadHoursAsync(BoardCredentials credentials, string id, CancellationToken cancellationToken)
	{
		var url = $"{NormalizeBaseUrl(credentials.BaseUrl)}/_apis/wit/workitems/{Uri.EscapeDataString(id)}?fields={CompletedWork},{RemainingWork}&api-version={ApiVersion}";
		using var doc = await SendAsync(credentials, HttpMethod.Get, url, null, cancellationToken)
			?? throw new BoardProviderException(BoardErrorKind.Remote, "El tablero no devolvió el work item.");
		var root = doc.RootElement;
		var rev = Prop(root, "rev") is { ValueKind: JsonValueKind.Number } r ? r.GetInt32() : 0;
		var fields = Prop(root, "fields");
		return (rev, fields is { } f1 ? Dec(f1, CompletedWork) : null, fields is { } f2 ? Dec(f2, RemainingWork) : null);
	}

	private async Task PatchAsync(BoardCredentials credentials, string id, List<object> ops, CancellationToken cancellationToken)
	{
		var url = $"{NormalizeBaseUrl(credentials.BaseUrl)}/_apis/wit/workitems/{Uri.EscapeDataString(id)}?api-version={ApiVersion}";
		using var _ = await SendAsync(credentials, HttpMethod.Patch, url, JsonContent(ops, "application/json-patch+json"), cancellationToken);
	}
}
