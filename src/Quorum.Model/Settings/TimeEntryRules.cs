namespace Quorum.Model.Settings;

/// <summary>Rules de load de hours de la company (type complejo de <see cref="CompanyProfile"/>).</summary>
public class TimeEntryRules
{
	/// <summary>Allows load hours en días futuros.</summary>
	public bool AllowFutureDays { get; set; }

	/// <summary>Máximo de hours por día y person.</summary>
	public decimal MaxHoursPerDay { get; set; } = 24m;

	/// <summary>Exige comment cuando el día supera la workday.</summary>
	public bool RequireCommentOnOvertime { get; set; }

	/// <summary>Una week approved no se can edit.</summary>
	public bool LockAfterApproval { get; set; } = true;
}
