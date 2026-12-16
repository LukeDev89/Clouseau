using Quorum.Model.Comun;
using Quorum.Model.Personas;

namespace Quorum.Model.Inventario;

/// <summary>Entry of an asset timeline (created, assigned, returned, status change, edit or free note).</summary>
public class AssetEvent : Entity
{
	public Guid AssetId { get; set; }
	public Asset Asset { get; set; } = null!;
	public DateTimeOffset At { get; set; }
	public AssetEventKind Kind { get; set; }
	/// <summary>Person involved (assignment or return).</summary>
	public Guid? PersonId { get; set; }
	public Person? Person { get; set; }
	public AssetStatus? Status { get; set; }
	public string? Notes { get; set; }
	public Guid? UserId { get; set; }
	public string? UserName { get; set; }
}
