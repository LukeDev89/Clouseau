using Quorum.Model.Common;

namespace Quorum.Model.Boards;

/// <summary>Activity type (Development, Meeting, Support...).</summary>
public class ActivityType : AuditableEntity
{
	public string Name { get; set; } = string.Empty;
	public bool RequiresComment { get; set; }
	public bool IsBillableDefault { get; set; } = true;
	public bool IsActive { get; set; } = true;
	public string? Color { get; set; }
}
