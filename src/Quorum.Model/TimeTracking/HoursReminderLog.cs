using Quorum.Model.Common;
using Quorum.Model.People;

namespace Quorum.Model.TimeTracking;

/// <summary>Reminder already sent (so the worker never repeats it): kind + person + reference date.</summary>
public class HoursReminderLog : Entity
{
	public Guid PersonId { get; set; }
	public Person Person { get; set; } = null!;

	/// <summary>"incomplete" (missing hours of a working day) or "submit" (send the week).</summary>
	public string Kind { get; set; } = string.Empty;

	/// <summary>Day with missing hours, or Monday of the week to submit.</summary>
	public DateOnly ReferenceDate { get; set; }

	public DateTimeOffset SentAt { get; set; }
}
