using Quorum.Model.Comun;

namespace Quorum.Model.Personas;

/// <summary>Equipo de trabajo.</summary>
public class Team : AuditableEntity
{
	public string Name { get; set; } = string.Empty;
	public string? Description { get; set; }
	public Guid? LeadPersonId { get; set; }
	public Person? LeadPerson { get; set; }
	public bool IsActive { get; set; } = true;
	public List<TeamMember> Members { get; set; } = [];
}
