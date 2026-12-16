using Quorum.Model.Comun;
using Quorum.Model.Personas;

namespace Quorum.Model.Feedback;

/// <summary>Evaluación de una persona por un evaluador en un ciclo.</summary>
public class FeedbackReview : AuditableEntity
{
	public Guid CycleId { get; set; }
	public FeedbackCycle Cycle { get; set; } = null!;
	public Guid PersonId { get; set; }
	public Person Person { get; set; } = null!;
	public Guid ReviewerPersonId { get; set; }
	public Person ReviewerPerson { get; set; } = null!;
	public FeedbackReviewStatus Status { get; set; }
	public string? Strengths { get; set; }
	public string? Improvements { get; set; }
	public string? Goals { get; set; }
	public DateTimeOffset? SharedAt { get; set; }
	public DateTimeOffset? AcknowledgedAt { get; set; }
	public List<FeedbackScore> Scores { get; set; } = [];
	public List<FeedbackComment> Comments { get; set; } = [];
}
