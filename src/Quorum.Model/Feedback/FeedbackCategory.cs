using Quorum.Model.Common;

namespace Quorum.Model.Feedback;

/// <summary>Category of feedback criteria.</summary>
public class FeedbackCategory : AuditableEntity
{
	public string Name { get; set; } = string.Empty;
	public int Order { get; set; }
	public List<FeedbackCriterion> Criteria { get; set; } = [];
}
