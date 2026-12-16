using Quorum.Model.Comun;
using Quorum.Model.Seguridad;

namespace Quorum.Model.Comunicacion;

/// <summary>Hasta cuándo leyó un usuario un canal.</summary>
public class ChannelReadState : AuditableEntity
{
	public Guid ChannelId { get; set; }
	public Channel Channel { get; set; } = null!;
	public Guid UserId { get; set; }
	public User User { get; set; } = null!;
	public DateTimeOffset LastReadAt { get; set; }
}
