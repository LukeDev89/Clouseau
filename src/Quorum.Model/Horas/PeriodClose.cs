using Quorum.Model.Comun;
using Quorum.Model.Seguridad;

namespace Quorum.Model.Horas;

/// <summary>Cierre mensual de horas.</summary>
public class PeriodClose : AuditableEntity
{
	public int Year { get; set; }
	public int Month { get; set; }
	public DateTimeOffset ClosedAt { get; set; }
	public Guid? ClosedById { get; set; }
	public User? ClosedBy { get; set; }
	public DateTimeOffset? ReopenedAt { get; set; }
}
