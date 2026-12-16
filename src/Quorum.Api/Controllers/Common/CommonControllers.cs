using Microsoft.AspNetCore.Authorization;
using Quorum.Contracts.Common;
using Quorum.Contracts.Notifications;
using Quorum.Services.Common;
using Quorum.Services.Notifications;

namespace Quorum.Api.Controllers.Common;

/// <summary>NotificationBell de avisos del user actual.</summary>
[Route("api/notifications")]
[Authorize]
public sealed class NotificationsController(INotificationService notifications) : QuorumControllerBase
{
	[HttpGet("summary")]
	public async Task<ActionResult<NotificationSummaryDto>> Summary([FromQuery] int take = 10, CancellationToken cancellationToken = default) =>
		Ok(await notifications.SummaryAsync(CurrentUserId, take, cancellationToken));

	[HttpGet]
	public async Task<ActionResult<PagedResult<NotificationDto>>> List([FromQuery] PageQuery query, [FromQuery] bool? unreadOnly, CancellationToken cancellationToken) =>
		Ok(await notifications.ListAsync(CurrentUserId, query, unreadOnly, cancellationToken));

	[HttpPost("{id:guid}/read")]
	public async Task<IActionResult> MarkRead(Guid id, CancellationToken cancellationToken)
	{
		await notifications.MarkReadAsync(CurrentUserId, id, cancellationToken);
		return NoContent();
	}

	[HttpPost("read-all")]
	public async Task<IActionResult> MarkAllRead(CancellationToken cancellationToken)
	{
		await notifications.MarkAllReadAsync(CurrentUserId, cancellationToken);
		return NoContent();
	}
}

/// <summary>Búsquedas de los selectores compartidos de la web (QPersonPicker, QProjectPicker).</summary>
[Route("api/lookups")]
[Authorize]
public sealed class LookupsController(ILookupService lookups) : QuorumControllerBase
{
	[HttpGet("people")]
	public async Task<ActionResult<IReadOnlyList<LookupItem>>> People([FromQuery] string? search, [FromQuery] bool includeInactive = false, [FromQuery] int take = 20, CancellationToken cancellationToken = default) =>
		Ok(await lookups.PeopleAsync(search, includeInactive, take, cancellationToken));

	[HttpGet("projects")]
	public async Task<ActionResult<IReadOnlyList<LookupItem>>> Projects([FromQuery] string? search, [FromQuery] bool includeClosed = false, [FromQuery] int take = 20, CancellationToken cancellationToken = default) =>
		Ok(await lookups.ProjectsAsync(search, includeClosed, take, cancellationToken));
}
