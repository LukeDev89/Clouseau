using Quorum.Model.Comun;

namespace Quorum.Model.Sistema;

/// <summary>Datos de la empresa (una sola fila: la instalación es de una empresa).</summary>
public class CompanyProfile : AuditableEntity
{
	public string Name { get; set; } = "Mi empresa";
	public string? LegalName { get; set; }
	public string? TaxId { get; set; }
	public Guid? LogoFileId { get; set; }
	public StoredFile? LogoFile { get; set; }
	public string DefaultCurrency { get; set; } = Currencies.Ars;
	public string ReportingCurrency { get; set; } = Currencies.Ars;
	/// <summary>Horas de la jornada laboral.</summary>
	public decimal WorkdayHours { get; set; } = 8m;
	/// <summary>Días hábiles de la semana.</summary>
	public WorkDays WorkWeek { get; set; } = WorkDays.MondayToFriday;
	public DayOfWeek WeekStartsOn { get; set; } = DayOfWeek.Monday;
	/// <summary>Zona horaria IANA de la empresa.</summary>
	public string Timezone { get; set; } = "America/Argentina/Buenos_Aires";
	/// <summary>Reglas de carga de horas.</summary>
	public TimeEntryRules TimeEntryRules { get; set; } = new();
}
