using Quorum.Model.Common;
using Quorum.Model.People;
using Quorum.Model.Projects;

namespace Quorum.Model.Boards;

/// <summary>Task (from an external board or internal) that hours are logged against.</summary>
public class WorkItem : AuditableEntity
{
	public Guid ProjectId { get; set; }
	public Project Project { get; set; } = null!;
	public WorkItemSource Source { get; set; }
	/// <summary>Board connection the item comes from (null for internal tasks).</summary>
	public Guid? BoardConnectionId { get; set; }
	public BoardConnection? BoardConnection { get; set; }
	/// <summary>Project link that imported the item (null for internal tasks or when the link was removed).</summary>
	public Guid? ProjectBoardLinkId { get; set; }
	public ProjectBoardLink? ProjectBoardLink { get; set; }
	public string? ExternalId { get; set; }
	public string? ExternalKey { get; set; }
	public string? Url { get; set; }
	public string Title { get; set; } = string.Empty;
	/// <summary>Internal tasks: optional description.</summary>
	public string? Description { get; set; }
	public string? Type { get; set; }
	public string? State { get; set; }
	public StateCategory StateCategory { get; set; }
	public string? AssigneeName { get; set; }
	public Guid? AssigneePersonId { get; set; }
	public Person? AssigneePerson { get; set; }
	public string? SprintName { get; set; }
	public DateOnly? SprintStart { get; set; }
	public DateOnly? SprintEnd { get; set; }
	public decimal? OriginalEstimateHours { get; set; }
	public decimal? RemainingHours { get; set; }
	public decimal? CompletedHours { get; set; }
	public decimal? StoryPoints { get; set; }
	public string? Priority { get; set; }
	public string? ParentExternalId { get; set; }
	public DateTimeOffset? ExternalChangedAt { get; set; }
	public DateTimeOffset? ClosedAt { get; set; }
	public bool IsActive { get; set; } = true;
}
