using Quorum.Model.Common;
using Quorum.Model.People;

namespace Quorum.Model.Clients;

/// <summary>Rate de sell por hour (por role y seniority) de un contract.</summary>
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
