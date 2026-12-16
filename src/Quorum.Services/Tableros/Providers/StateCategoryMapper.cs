using Quorum.Model.Tableros;

namespace Quorum.Services.Tableros.Providers;

/// <summary>Normalizes the states of each board to <see cref="StateCategory"/>.</summary>
public static class StateCategoryMapper
{
	private static readonly HashSet<string> AzureDone = new(StringComparer.OrdinalIgnoreCase) { "Done", "Closed", "Removed", "Resolved", "Completed", "Cut", "Inactive" };

	private static readonly HashSet<string> AzureToDo = new(StringComparer.OrdinalIgnoreCase)
	{
		"New", "To Do", "ToDo", "Proposed", "Approved", "Open", "Design", "Ready", "Backlog",
	};

	/// <summary>
	/// Azure DevOps: the REST API does not return the state category of the process, so it goes by the state names of the Agile, Scrum, CMMI
	/// and Basic processes (and common custom ones). Anything else is InProgress.
	/// </summary>
	public static StateCategory FromAzure(string? state)
	{
		if (string.IsNullOrWhiteSpace(state))
			return StateCategory.ToDo;
		var s = state.Trim();
		if (AzureDone.Contains(s))
			return StateCategory.Done;
		return AzureToDo.Contains(s) ? StateCategory.ToDo : StateCategory.InProgress;
	}

	/// <summary>Azure DevOps "Removed": the item no longer counts (inactive in Quorum).</summary>
	public static bool IsAzureRemoved(string? state) => string.Equals(state?.Trim(), "Removed", StringComparison.OrdinalIgnoreCase);

	/// <summary>Jira: status category key (new, indeterminate, done); without it, the status name.</summary>
	public static StateCategory FromJira(string? categoryKey, string? statusName = null) => categoryKey?.Trim().ToLowerInvariant() switch
	{
		"new" => StateCategory.ToDo,
		"indeterminate" => StateCategory.InProgress,
		"done" => StateCategory.Done,
		_ => FromAzure(statusName),
	};
}
