using Quorum.Model.Common;

namespace Quorum.Model.People;

/// <summary>Cost monthly de una person current from una date.</summary>
public class PersonCostRate : AuditableEntity
{
	public Guid PersonId { get; set; }
	public Person Person { get; set; } = null!;
	public DateOnly ValidFrom { get; set; }
	public decimal MonthlyCost { get; set; }
	public string Currency { get; set; } = Currencies.Ars;
	/// <summary>TimeTracking monthly (por default workday * 21 días hábiles average).</summary>
	public decimal MonthlyHours { get; set; }
	/// <summary>MonthlyCost / MonthlyHours (calculated al save).</summary>
	public decimal HourlyCost { get; set; }
}
