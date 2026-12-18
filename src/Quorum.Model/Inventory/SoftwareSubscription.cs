using Quorum.Model.Common;

namespace Quorum.Model.Inventory;

/// <summary>
/// Software subscription the company pays for (Office, IDEs, design tools). Not to be confused with product licenses (those belong to Bassline).
/// <see cref="Cost"/> is the total amount of one billing period for all seats.
/// </summary>
public class SoftwareSubscription : AuditableEntity
{
	public string Name { get; set; } = string.Empty;
	public string? Vendor { get; set; }
	public int Seats { get; set; }
	public decimal Cost { get; set; }
	public string Currency { get; set; } = Currencies.Ars;
	public BillingPeriod BillingPeriod { get; set; }
	/// <summary>First day the subscription is paid (start of the cost).</summary>
	public DateOnly StartDate { get; set; }
	/// <summary>Last day it is paid (cancelled); null = still active.</summary>
	public DateOnly? EndDate { get; set; }
	public DateOnly? RenewalDate { get; set; }
	/// <summary>Renewal date for which the reminder was already sent (avoids repeating the notification).</summary>
	public DateOnly? RenewalNotifiedFor { get; set; }
	public string? Notes { get; set; }
	public List<SoftwareSubscriptionAssignment> Assignments { get; set; } = [];
}
