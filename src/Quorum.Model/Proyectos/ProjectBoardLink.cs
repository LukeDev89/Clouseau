using Quorum.Model.Comun;
using Quorum.Model.Tableros;

namespace Quorum.Model.Proyectos;

/// <summary>Vínculo de un proyecto con un proyecto externo de un tablero.</summary>
public class ProjectBoardLink : AuditableEntity
{
	public Guid ProjectId { get; set; }
	public Project Project { get; set; } = null!;
	public Guid BoardConnectionId { get; set; }
	public BoardConnection BoardConnection { get; set; } = null!;
	public string ExternalProjectId { get; set; } = string.Empty;
	public string? ExternalProjectName { get; set; }
	/// <summary>Área/equipo en Azure DevOps o JQL extra en Jira.</summary>
	public string? Filter { get; set; }
	public int ImportClosedDays { get; set; } = 30;
}
