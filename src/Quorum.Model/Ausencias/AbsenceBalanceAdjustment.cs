using Quorum.Model.Comun;

namespace Quorum.Model.Ausencias;

/// <summary>Manual adjustment of a balance (history behind <see cref="AbsenceBalance.AdjustmentDays"/>).</summary>
public class AbsenceBalanceAdjustment : AuditableEntity
{
	public Guid AbsenceBalanceId { get; set; }
	public AbsenceBalance AbsenceBalance { get; set; } = null!;
	/// <summary>Days added (positive) or removed (negative).</summary>
	public decimal Days { get; set; }
	public string Note { get; set; } = string.Empty;
}
