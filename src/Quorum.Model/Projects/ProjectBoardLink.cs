using Quorum.Model.Common;
using Quorum.Model.Boards;

namespace Quorum.Model.Projects;

/// <summary>Link between a project and an external board project.</summary>
public class ProjectBoardLink : AuditableEntity
{
	public Guid ProjectId { get; set; }
	public Project Project { get; set; } = null!;
	public Guid BoardConnectionId { get; set; }
	public BoardConnection BoardConnection { get; set; } = null!;
	public string ExternalProjectId { get; set; } = string.Empty;
	public string? ExternalProjectName { get; set; }
	/// <summary>Area/team in Azure DevOps or extra JQL in Jira.</summary>
	public string? Filter { get; set; }
	public int ImportClosedDays { get; set; } = 30;
}
