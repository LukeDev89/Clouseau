using Quorum.Model.Common;

namespace Quorum.Model.Feedback;

/// <summary>Cycle de evaluación.</summary>
public class FeedbackCycle : AuditableEntity
{
	public string Name { get; set; } = string.Empty;
	public DateOnly StartDate { get; set; }
	public DateOnly EndDate { get; set; }
	public FeedbackCycleStatus Status { get; set; }
	public List<FeedbackReview> Reviews { get; set; } = [];
}
