using Quorum.Model.Common;

namespace Quorum.Model.People;

/// <summary>A person's account in an external provider (maps board assignees).</summary>
public class PersonExternalAccount : AuditableEntity
{
	public Guid PersonId { get; set; }
	public Person Person { get; set; } = null!;
	public ExternalProvider Provider { get; set; }
	public string ExternalId { get; set; } = string.Empty;
	public string? DisplayName { get; set; }
	public string? Email { get; set; }
}
