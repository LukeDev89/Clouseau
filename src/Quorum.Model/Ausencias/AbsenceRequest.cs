using Quorum.Model.Comun;
using Quorum.Model.Personas;
using Quorum.Model.Seguridad;
using Quorum.Model.Sistema;

namespace Quorum.Model.Ausencias;

/// <summary>Solicitud de ausencia.</summary>
public class AbsenceRequest : AuditableEntity
{
	public Guid PersonId { get; set; }
	public Person Person { get; set; } = null!;
	public Guid AbsenceTypeId { get; set; }
	public AbsenceType AbsenceType { get; set; } = null!;
	public DateOnly StartDate { get; set; }
	public DateOnly EndDate { get; set; }
	public bool HalfDay { get; set; }
	public decimal Days { get; set; }
	public string? Comment { get; set; }
	public Guid? AttachmentFileId { get; set; }
	public StoredFile? AttachmentFile { get; set; }
	public AbsenceStatus Status { get; set; }
	public Guid? DecidedById { get; set; }
	public User? DecidedBy { get; set; }
	public DateTimeOffset? DecidedAt { get; set; }
	public string? DecisionComment { get; set; }
	/// <summary>When the requester cancelled it (pending, or approved before it started).</summary>
	public DateTimeOffset? CancelledAt { get; set; }
}
