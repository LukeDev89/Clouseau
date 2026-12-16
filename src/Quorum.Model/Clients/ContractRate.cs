using Quorum.Model.Common;
using Quorum.Model.People;

namespace Quorum.Model.Clients;

/// <summary>Hourly sell rate (by role and seniority) of a contract.</summary>
public class ContractRate : AuditableEntity
{
	public Guid ContractId { get; set; }
	public Contract Contract { get; set; } = null!;
	public Guid? JobRoleId { get; set; }
	public JobRole? JobRole { get; set; }
	public Guid? SeniorityId { get; set; }
	public Seniority? Seniority { get; set; }
	public decimal HourlyRate { get; set; }
}
