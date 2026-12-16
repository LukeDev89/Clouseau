namespace Quorum.Model.Sistema;

/// <summary>Reglas de carga de horas de la empresa (tipo complejo de <see cref="CompanyProfile"/>).</summary>
public class TimeEntryRules
{
	/// <summary>Permite cargar horas en días futuros.</summary>
	public bool AllowFutureDays { get; set; }

	/// <summary>Máximo de horas por día y persona.</summary>
	public decimal MaxHoursPerDay { get; set; } = 24m;

	/// <summary>Exige comentario cuando el día supera la jornada.</summary>
	public bool RequireCommentOnOvertime { get; set; }

	/// <summary>Una semana aprobada no se puede editar.</summary>
	public bool LockAfterApproval { get; set; } = true;
}
