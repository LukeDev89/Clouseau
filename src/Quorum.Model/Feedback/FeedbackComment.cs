using Quorum.Model.Common;
using Quorum.Model.Security;

namespace Quorum.Model.Feedback;

/// <summary>Comment on a review.</summary>
public class FeedbackComment : AuditableEntity
{
	public Guid ReviewId { get; set; }
	public FeedbackReview Review { get; set; } = null!;
	public Guid AuthorUserId { get; set; }
	public User AuthorUser { get; set; } = null!;
	public string Body { get; set; } = string.Empty;
}
