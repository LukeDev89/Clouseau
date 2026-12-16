using Quorum.Model.Common;

namespace Quorum.Model.Settings;

/// <summary>Data de la company (una sola row: la instalación es de una company).</summary>
public class CompanyProfile : AuditableEntity
{
	public string Name { get; set; } = "Mi empresa";
	public string? LegalName { get; set; }
	public string? TaxId { get; set; }
	public Guid? LogoFileId { get; set; }
	public StoredFile? LogoFile { get; set; }
	public string DefaultCurrency { get; set; } = Currencies.Ars;
	public string ReportingCurrency { get; set; } = Currencies.Ars;
	/// <summary>TimeTracking de la workday work.</summary>
	public decimal WorkdayHours { get; set; } = 8m;
	/// <summary>Días hábiles de la week.</summary>
	public WorkDays WorkWeek { get; set; } = WorkDays.MondayToFriday;
	public DayOfWeek WeekStartsOn { get; set; } = DayOfWeek.Monday;
	/// <summary>Zone time IANA de la company.</summary>
	public string Timezone { get; set; } = "America/Argentina/Buenos_Aires";
	/// <summary>Rules de load de hours.</summary>
	public TimeEntryRules TimeEntryRules { get; set; } = new();
}
