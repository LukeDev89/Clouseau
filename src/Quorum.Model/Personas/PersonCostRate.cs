using Quorum.Model.Comun;

namespace Quorum.Model.Personas;

/// <summary>Costo mensual de una persona vigente desde una fecha.</summary>
public class PersonCostRate : AuditableEntity
{
	public Guid PersonId { get; set; }
	public Person Person { get; set; } = null!;
	public DateOnly ValidFrom { get; set; }
	public decimal MonthlyCost { get; set; }
	public string Currency { get; set; } = Currencies.Ars;
	/// <summary>Horas mensuales (por defecto jornada * 21 días hábiles promedio).</summary>
	public decimal MonthlyHours { get; set; }
	/// <summary>MonthlyCost / MonthlyHours (calculado al guardar).</summary>
	public decimal HourlyCost { get; set; }
}
