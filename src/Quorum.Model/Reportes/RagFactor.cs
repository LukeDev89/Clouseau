using Quorum.Model.Comun;

namespace Quorum.Model.Reportes;

/// <summary>Factor del RAG semanal (automático con métrica o manual).</summary>
public class RagFactor : AuditableEntity
{
	public string Name { get; set; } = string.Empty;
	public string? Description { get; set; }
	public RagFactorKind Kind { get; set; }
	public RagMetric? MetricCode { get; set; }
	public decimal? AmberThreshold { get; set; }
	public decimal? RedThreshold { get; set; }
	public decimal Weight { get; set; } = 1m;
	public bool IsActive { get; set; } = true;
	public int Order { get; set; }
}
