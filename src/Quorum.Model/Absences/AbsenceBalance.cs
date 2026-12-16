using Quorum.Model.Common;
using Quorum.Model.People;

namespace Quorum.Model.Absences;

/// <summary>Balance annual de un type de absence de una person.</summary>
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
