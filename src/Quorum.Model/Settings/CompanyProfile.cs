using Quorum.Model.Common;

namespace Quorum.Model.Settings;

/// <summary>Company data (a single row: each installation belongs to one company).</summary>
public class CompanyProfile : AuditableEntity
{
	public string Name { get; set; } = "Mi empresa";
	public string? LegalName { get; set; }
	public string? TaxId { get; set; }
	public Guid? LogoFileId { get; set; }
	public StoredFile? LogoFile { get; set; }
	public string DefaultCurrency { get; set; } = Currencies.Ars;
	public string ReportingCurrency { get; set; } = Currencies.Ars;
	/// <summary>Hours of the working day.</summary>
	public decimal WorkdayHours { get; set; } = 8m;
	/// <summary>Working days of the week.</summary>
	public WorkDays WorkWeek { get; set; } = WorkDays.MondayToFriday;
	public DayOfWeek WeekStartsOn { get; set; } = DayOfWeek.Monday;
	/// <summary>IANA time zone of the company.</summary>
	public string Timezone { get; set; } = "America/Argentina/Buenos_Aires";
	/// <summary>Time entry rules.</summary>
	public TimeEntryRules TimeEntryRules { get; set; } = new();
}
