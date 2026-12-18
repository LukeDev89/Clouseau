using Quorum.Contracts.Common;

namespace Quorum.Contracts.Boards;

/// <summary>Board providers as they travel in the API (text).</summary>
public static class BoardProviders
{
	public const string AzureDevOps = "AzureDevOps";
	public const string Jira = "Jira";

	public static IReadOnlyList<string> All { get; } = [AzureDevOps, Jira];
}

/// <summary>Sync states as they travel in the API (text).</summary>
public static class SyncStates
{
	public const string Running = "Running";
	public const string Succeeded = "Succeeded";
	public const string Failed = "Failed";
}

/// <summary>Normalized state categories as they travel in the API (text).</summary>
public static class StateCategories
{
	public const string ToDo = "ToDo";
	public const string InProgress = "InProgress";
	public const string Done = "Done";
}

/// <summary>
/// Board connection of a team. The token is never returned: <see cref="HasToken"/> only says whether one is stored. <see cref="CanManage"/>:
/// the current user configures it (they lead its team or have Boards.ConfigureAll).
/// </summary>
public sealed record BoardConnectionDto(
	Guid Id,
	string Name,
	string Provider,
	string BaseUrl,
	string? UserEmail,
	bool HasToken,
	string? SprintField,
	string? StoryPointsField,
	bool PushHoursBack,
	bool IsActive,
	DateTimeOffset? LastSyncAt,
	string? LastSyncStatus,
	string? LastSyncErrorCode,
	string? LastSyncError,
	int LinkCount,
	int ActiveItemCount,
	Guid? TeamId = null,
	string? TeamName = null,
	bool CanManage = false);

/// <summary>Create or update a connection. Token: empty on update keeps the stored one.</summary>
public sealed class SaveBoardConnectionRequest
{
	/// <summary>Team that owns the connection (required; one the user leads, any with Boards.ConfigureAll).</summary>
	public Guid? TeamId { get; set; }
	public string Name { get; set; } = string.Empty;
	public string Provider { get; set; } = BoardProviders.AzureDevOps;
	public string BaseUrl { get; set; } = string.Empty;
	public string? UserEmail { get; set; }
	public string? Token { get; set; }
	public string? SprintField { get; set; }
	public string? StoryPointsField { get; set; }
	public bool PushHoursBack { get; set; }
	public bool IsActive { get; set; } = true;
}

/// <summary>
/// "Test connection": with the data of the form (not saved yet). If <see cref="ConnectionId"/> is set and <see cref="Token"/> is empty, the stored
/// token of that connection is used.
/// </summary>
public sealed class TestBoardConnectionRequest
{
	public Guid? ConnectionId { get; set; }
	public string Provider { get; set; } = BoardProviders.AzureDevOps;
	public string BaseUrl { get; set; } = string.Empty;
	public string? UserEmail { get; set; }
	public string? Token { get; set; }
}

/// <summary>Result of "Test connection". <see cref="ErrorCode"/> is a stable code of ErrorCodes.Boards.</summary>
public sealed record BoardTestResultDto(bool Success, string? AccountName, int? ProjectCount, string? ErrorCode, string? Error);

/// <summary>Project of the external board.</summary>
public sealed record RemoteProjectDto(string Id, string Name, string? Key);

/// <summary>A sync run of a connection.</summary>
public sealed record SyncRunDto(Guid Id, DateTimeOffset StartedAt, DateTimeOffset? FinishedAt, string Status, int ItemsUpserted, int ItemsDeactivated, string? Trigger, string? ErrorCode, string? Error);

/// <summary>Link between a Quorum project and an external project.</summary>
public sealed record ProjectBoardLinkDto(
	Guid Id,
	Guid ProjectId,
	string ProjectCode,
	string ProjectName,
	Guid BoardConnectionId,
	string ExternalProjectId,
	string? ExternalProjectName,
	string? Filter,
	int ImportClosedDays,
	int ActiveItemCount,
	DateTimeOffset? LastChangeAt);

public sealed class SaveProjectBoardLinkRequest
{
	public Guid ProjectId { get; set; }
	public string ExternalProjectId { get; set; } = string.Empty;
	public string? ExternalProjectName { get; set; }
	/// <summary>Azure DevOps: area path (items UNDER it). Jira: extra JQL joined with AND.</summary>
	public string? Filter { get; set; }
	public int ImportClosedDays { get; set; } = 30;
}

/// <summary>Activity type (Development, Meeting...).</summary>
public sealed record ActivityTypeDto(Guid Id, string Name, bool RequiresComment, bool IsBillableDefault, bool IsActive, string? Color, int EntryCount);

public sealed class SaveActivityTypeRequest
{
	public string Name { get; set; } = string.Empty;
	public bool RequiresComment { get; set; }
	public bool IsBillableDefault { get; set; } = true;
	public bool IsActive { get; set; } = true;
	public string? Color { get; set; }
}

/// <summary>Work item (external or internal) as seen in lists.</summary>
public sealed record WorkItemDto(
	Guid Id,
	Guid ProjectId,
	string ProjectCode,
	string ProjectName,
	string? ProjectColor,
	string Source,
	string? ExternalKey,
	string? Url,
	string Title,
	string? Description,
	string? Type,
	string? State,
	string StateCategory,
	Guid? AssigneePersonId,
	string? AssigneeName,
	string? SprintName,
	DateOnly? SprintStart,
	DateOnly? SprintEnd,
	decimal? OriginalEstimateHours,
	decimal? RemainingHours,
	decimal? CompletedHours,
	decimal? StoryPoints,
	string? Priority,
	bool IsActive,
	DateTimeOffset? ClosedAt);

/// <summary>Internal task of a project (WorkItem with Source = Internal).</summary>
public sealed class SaveInternalTaskRequest
{
	public string Title { get; set; } = string.Empty;
	public string? Description { get; set; }
	public string? Type { get; set; }
	/// <summary>ToDo, InProgress or Done.</summary>
	public string StateCategory { get; set; } = StateCategories.ToDo;
	/// <summary>Null: available to everyone assigned to the project.</summary>
	public Guid? AssigneePersonId { get; set; }
	public decimal? OriginalEstimateHours { get; set; }
	public bool IsActive { get; set; } = true;
}

public sealed class InternalTaskQuery : PageQuery
{
	public bool? Active { get; set; }
}

/// <summary>"My tasks" query: active items assigned to the current person (current sprint first).</summary>
public sealed class MyTasksQuery : PageQuery
{
	public Guid? ProjectId { get; set; }
	/// <summary>Include items already in Done (still active). Default false.</summary>
	public bool IncludeDone { get; set; }
}

/// <summary>A task in "My tasks" (for the timesheet side panel).</summary>
public sealed record MyTaskDto(
	Guid Id,
	Guid ProjectId,
	string ProjectCode,
	string ProjectName,
	string? ProjectColor,
	string Source,
	string? ExternalKey,
	string? Url,
	string Title,
	string? Type,
	string? State,
	string StateCategory,
	string? SprintName,
	DateOnly? SprintStart,
	DateOnly? SprintEnd,
	bool InCurrentSprint,
	decimal? RemainingHours,
	decimal? CompletedHours,
	decimal? OriginalEstimateHours);
