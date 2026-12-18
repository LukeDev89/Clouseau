namespace Quorum.Model.Common;

/// <summary>Entity with a Guid identifier (version 7: sortable by creation date, good for PostgreSQL indexes).</summary>
public abstract class Entity
{
	public Guid Id { get; set; } = Guid.CreateVersion7();
}

/// <summary>
/// Auditable entity: the Quorum.Persistence interceptor fills <see cref="CreatedAt"/>/<see cref="CreatedBy"/> on insert and
/// <see cref="UpdatedAt"/>/<see cref="UpdatedBy"/> on update, using the injected clock (TimeProvider) and the current user.
/// </summary>
public interface IAuditable
{
	DateTimeOffset CreatedAt { get; set; }
	Guid? CreatedBy { get; set; }
	DateTimeOffset? UpdatedAt { get; set; }
	Guid? UpdatedBy { get; set; }
}

/// <summary>Base of almost all entities: Id + audit fields.</summary>
public abstract class AuditableEntity : Entity, IAuditable
{
	public DateTimeOffset CreatedAt { get; set; }
	public Guid? CreatedBy { get; set; }
	public DateTimeOffset? UpdatedAt { get; set; }
	public Guid? UpdatedBy { get; set; }
}
