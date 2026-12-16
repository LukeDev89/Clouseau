using Quorum.Model.Comun;

namespace Quorum.Model.Ausencias;

/// <summary>Tipo de ausencia (Vacaciones, Enfermedad...).</summary>
public class AbsenceType : AuditableEntity
{
	public string Name { get; set; } = string.Empty;
	public bool IsPaid { get; set; } = true;
	public bool RequiresAttachment { get; set; }
	public int? MaxConsecutiveDays { get; set; }
	public int? MaxDaysPerYear { get; set; }
	public decimal? AnnualAllowanceDays { get; set; }
	public int? AllowanceStartsMonth { get; set; }
	public bool CountsWorkingDaysOnly { get; set; } = true;
	public bool AllowHalfDay { get; set; }
	/// <summary>Allows requests that start in the past (for example, sick leave reported after the fact).</summary>
	public bool AllowPastDates { get; set; }
	public string? HelperMessage { get; set; }
	public string? Color { get; set; }
	public bool IsActive { get; set; } = true;
}
