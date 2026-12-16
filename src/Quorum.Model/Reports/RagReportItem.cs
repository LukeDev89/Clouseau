using Quorum.Model.Common;

namespace Quorum.Model.Reports;

/// <summary>Status de un factor en un RAG semanal.</summary>
public class RagReportItem : AuditableEntity
{
	public Guid RagReportId { get; set; }
	public RagReport RagReport { get; set; } = null!;
	public Guid RagFactorId { get; set; }
	public RagFactor RagFactor { get; set; } = null!;
	public RagStatus Status { get; set; }
	public decimal? Value { get; set; }
	public string? Comment { get; set; }
}
