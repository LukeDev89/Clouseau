namespace Quorum.Model.Settings;

/// <summary>Company time entry rules (complex type of <see cref="CompanyProfile"/>).</summary>
public class TimeEntryRules
{
	/// <summary>Allows logging hours on future days.</summary>
	public bool AllowFutureDays { get; set; }

	/// <summary>Maximum hours per day and person.</summary>
	public decimal MaxHoursPerDay { get; set; } = 24m;

	/// <summary>Requires a comment when the day exceeds the workday.</summary>
	public bool RequireCommentOnOvertime { get; set; }

	/// <summary>An approved week cannot be edited.</summary>
	public bool LockAfterApproval { get; set; } = true;
}
