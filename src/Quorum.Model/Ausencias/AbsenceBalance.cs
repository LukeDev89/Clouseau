using Quorum.Model.Comun;
using Quorum.Model.Personas;

namespace Quorum.Model.Ausencias;

/// <summary>Saldo anual de un tipo de ausencia de una persona.</summary>
public class AbsenceBalance : AuditableEntity
{
	public Guid PersonId { get; set; }
	public Person Person { get; set; } = null!;
	public Guid AbsenceTypeId { get; set; }
	public AbsenceType AbsenceType { get; set; } = null!;
	public int Year { get; set; }
	public decimal AllowanceDays { get; set; }
	public decimal CarriedOverDays { get; set; }
	public decimal AdjustmentDays { get; set; }
	public string? Notes { get; set; }
}
