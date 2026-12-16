using Quorum.Model.Common;
using Quorum.Model.Boards;

namespace Quorum.Model.Projects;

/// <summary>Vínculo de un project with un project externo de un tablero.</summary>
public class ProjectBoardLink : AuditableEntity
{
	public Guid ProjectId { get; set; }
	public Project Project { get; set; } = null!;
	public Guid BoardConnectionId { get; set; }
	public BoardConnection BoardConnection { get; set; } = null!;
	public string ExternalProjectId { get; set; } = string.Empty;
	public string? ExternalProjectName { get; set; }
	/// <summary>Área/team en Azure DevOps o JQL extra en Jira.</summary>
	public string? Filter { get; set; }
	public int ImportClosedDays { get; set; } = 30;
}
