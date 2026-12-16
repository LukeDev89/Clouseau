using Quorum.Model.Comun;
using Quorum.Model.Personas;

namespace Quorum.Model.Clientes;

/// <summary>Tarifa de venta por hora (por rol y seniority) de un contrato.</summary>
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
