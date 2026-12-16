using Quorum.Model.Common;
using Quorum.Model.Communication;
using Quorum.Model.Projects;
using Quorum.Model.Security;

namespace Quorum.Model.Reports;

/// <summary>RAG semanal de un project.</summary>
public class RagReport : AuditableEntity
{
	public Guid ProjectId { get; set; }
	public Project Project { get; set; } = null!;
	public DateOnly WeekStart { get; set; }
	public RagStatus ComputedStatus { get; set; }
	public RagStatus OverallStatus { get; set; }
	public string? OverrideReason { get; set; }
	public string? Summary { get; set; }
	public string? Achievements { get; set; }
	public string? Risks { get; set; }
	public string? NextSteps { get; set; }
	public Guid AuthorUserId { get; set; }
	public User AuthorUser { get; set; } = null!;
	public DateTimeOffset? PublishedAt { get; set; }
	public Guid? PostId { get; set; }
	public Post? Post { get; set; }
	public List<RagReportItem> Items { get; set; } = [];
}
