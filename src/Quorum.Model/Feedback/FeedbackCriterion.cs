using Quorum.Model.Common;

namespace Quorum.Model.Feedback;

/// <summary>Criterio evaluado en el feedback.</summary>
public class FeedbackCriterion : AuditableEntity
{
	public Guid CategoryId { get; set; }
	public FeedbackCategory Category { get; set; } = null!;
	public string Name { get; set; } = string.Empty;
	public string? Description { get; set; }
	public int Order { get; set; }
	public bool IsActive { get; set; } = true;
}
