using Quorum.Model.Common;

namespace Quorum.Model.People;

/// <summary>Monthly cost of a person, effective from a date.</summary>
public class PersonCostRate : AuditableEntity
{
	public Guid PersonId { get; set; }
	public Person Person { get; set; } = null!;
	public DateOnly ValidFrom { get; set; }
	public decimal MonthlyCost { get; set; }
	public string Currency { get; set; } = Currencies.Ars;
	/// <summary>Monthly hours (by default workday * 21 average working days).</summary>
	public decimal MonthlyHours { get; set; }
	/// <summary>MonthlyCost / MonthlyHours (calculated on save).</summary>
	public decimal HourlyCost { get; set; }
}
