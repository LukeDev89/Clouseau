using Quorum.Model.Comun;
using Quorum.Model.Personas;
using Quorum.Model.Proyectos;

namespace Quorum.Model.Comunicacion;

/// <summary>Canal del muro.</summary>
public class Channel : AuditableEntity
{
	public ChannelKind Kind { get; set; }
	public string Name { get; set; } = string.Empty;
	public Guid? TeamId { get; set; }
	public Team? Team { get; set; }
	public Guid? ProjectId { get; set; }
	public Project? Project { get; set; }
	public bool IsArchived { get; set; }
	public List<Post> Posts { get; set; } = [];
}
