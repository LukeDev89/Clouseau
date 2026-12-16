using Quorum.Model.Common;
using Quorum.Model.Security;

namespace Quorum.Model.Communication;

/// <summary>Up to when a user has read a channel.</summary>
public class ChannelReadState : AuditableEntity
{
	public Guid ChannelId { get; set; }
	public Channel Channel { get; set; } = null!;
	public Guid UserId { get; set; }
	public User User { get; set; } = null!;
	public DateTimeOffset LastReadAt { get; set; }
}
