using Quorum.Model.Common;

namespace Quorum.Model.Feedback;

/// <summary>Calificación de un criterio en una evaluación.</summary>
public class FeedbackScore : AuditableEntity
{
	public Guid ReviewId { get; set; }
	public FeedbackReview Review { get; set; } = null!;
	public Guid CriterionId { get; set; }
	public FeedbackCriterion Criterion { get; set; } = null!;
	public FeedbackRating Rating { get; set; }
	public string? Comment { get; set; }
}
