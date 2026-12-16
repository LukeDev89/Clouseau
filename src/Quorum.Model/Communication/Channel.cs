using Quorum.Model.Common;
using Quorum.Model.People;
using Quorum.Model.Projects;

namespace Quorum.Model.Communication;

/// <summary>Channel del wall.</summary>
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
