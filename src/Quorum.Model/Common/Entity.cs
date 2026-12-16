namespace Quorum.Model.Common;

/// <summary>Entidad with identificador Guid (versión 7: ordenable por date de creación, buena para los índices de PostgreSQL).</summary>
public abstract class Entity
{
	public Guid Id { get; set; } = Guid.CreateVersion7();
}

/// <summary>
/// Entidad auditable: el interceptor de Quorum.Persistence completa <see cref="CreatedAt"/>/<see cref="CreatedBy"/> al insertar y
/// <see cref="UpdatedAt"/>/<see cref="UpdatedBy"/> al modificar, with el reloj inyectado (TimeProvider) y el user actual.
/// </summary>
public interface IAuditable
{
	DateTimeOffset CreatedAt { get; set; }
	Guid? CreatedBy { get; set; }
	DateTimeOffset? UpdatedAt { get; set; }
	Guid? UpdatedBy { get; set; }
}

/// <summary>Base de casi all las entidades: Id + campos de auditoría.</summary>
public abstract class AuditableEntity : Entity, IAuditable
{
	public DateTimeOffset CreatedAt { get; set; }
	public Guid? CreatedBy { get; set; }
	public DateTimeOffset? UpdatedAt { get; set; }
	public Guid? UpdatedBy { get; set; }
}
