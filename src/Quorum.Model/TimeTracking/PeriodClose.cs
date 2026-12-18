using Quorum.Model.Common;
using Quorum.Model.Security;

namespace Quorum.Model.TimeTracking;

/// <summary>Closing monthly de hours.</summary>
public class PeriodClose : AuditableEntity
{
	public int Year { get; set; }
	public int Month { get; set; }
	public DateTimeOffset ClosedAt { get; set; }
	public Guid? ClosedById { get; set; }
	public User? ClosedBy { get; set; }
	public DateTimeOffset? ReopenedAt { get; set; }
}
