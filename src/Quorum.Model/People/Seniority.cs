using Quorum.Model.Common;

namespace Quorum.Model.People;

/// <summary>Seniority (Trainee, Junior, Semi senior, Senior...).</summary>
public class Seniority : AuditableEntity
{
	public string Name { get; set; } = string.Empty;
	public int Order { get; set; }
}
