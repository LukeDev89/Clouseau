using Microsoft.AspNetCore.Authorization;
using Quorum.Contracts.Comun;
using Quorum.Contracts.Notificaciones;
using Quorum.Services.Comun;
using Quorum.Services.Notificaciones;

namespace Quorum.Api.Controllers.Comun;

/// <summary>Campana de avisos del usuario actual.</summary>
[Route("api/notificaciones")]
[Authorize]
public sealed class NotificacionesController(INotificationService notifications) : QuorumControllerBase
{
	[HttpGet("resumen")]
	public async Task<ActionResult<NotificationSummaryDto>> Summary([FromQuery] int take = 10, CancellationToken cancellationToken = default) =>
		Ok(await notifications.SummaryAsync(CurrentUserId, take, cancellationToken));

	[HttpGet]
	public async Task<ActionResult<PagedResult<NotificationDto>>> List([FromQuery] PageQuery query, [FromQuery] bool? unreadOnly, CancellationToken cancellationToken) =>
		Ok(await notifications.ListAsync(CurrentUserId, query, unreadOnly, cancellationToken));

	[HttpPost("{id:guid}/leida")]
	public async Task<IActionResult> MarkRead(Guid id, CancellationToken cancellationToken)
	{
		await notifications.MarkReadAsync(CurrentUserId, id, cancellationToken);
		return NoContent();
	}

	[HttpPost("leidas")]
	public async Task<IActionResult> MarkAllRead(CancellationToken cancellationToken)
	{
		await notifications.MarkAllReadAsync(CurrentUserId, cancellationToken);
		return NoContent();
	}
}

/// <summary>Búsquedas de los selectores compartidos de la web (QSelectorPersona, QSelectorProyecto).</summary>
[Route("api/lookups")]
[Authorize]
public sealed class LookupsController(ILookupService lookups) : QuorumControllerBase
{
	[HttpGet("personas")]
	public async Task<ActionResult<IReadOnlyList<LookupItem>>> Personas([FromQuery] string? search, [FromQuery] bool includeInactive = false, [FromQuery] int take = 20, CancellationToken cancellationToken = default) =>
		Ok(await lookups.PersonasAsync(search, includeInactive, take, cancellationToken));

	[HttpGet("proyectos")]
	public async Task<ActionResult<IReadOnlyList<LookupItem>>> Proyectos([FromQuery] string? search, [FromQuery] bool includeClosed = false, [FromQuery] int take = 20, CancellationToken cancellationToken = default) =>
		Ok(await lookups.ProyectosAsync(search, includeClosed, take, cancellationToken));
}
