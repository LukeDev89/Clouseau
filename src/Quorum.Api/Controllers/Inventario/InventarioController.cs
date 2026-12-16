using Microsoft.AspNetCore.Authorization;
using Quorum.Contracts.Comun;
using Quorum.Contracts.Inventario;
using Quorum.Services.Inventario;

namespace Quorum.Api.Controllers.Inventario;

/// <summary>
/// Inventory (routes under /api/inventario). Reading needs Inventario.Ver and changes Inventario.Editar; "mine" (Mis equipos) is open to any
/// signed-in user and the equipment of a person to whoever can see that person.
/// </summary>
[Route("api/inventario")]
[Authorize]
public sealed class InventarioController(IAssetService assets, ISubscriptionService subscriptions, IInventoryOverviewService overview, IInventoryCostService costs)
	: QuorumControllerBase
{
	[HttpGet("summary")]
	[HasPermission(QuorumPermissions.Inventario.Ver)]
	public async Task<ActionResult<InventorySummaryDto>> Summary(CancellationToken cancellationToken) => Ok(await overview.SummaryAsync(cancellationToken));

	[HttpGet("costs")]
	[HasPermission(QuorumPermissions.Inventario.Ver)]
	public async Task<ActionResult<IReadOnlyList<InventoryMonthlyCostDto>>> Costs([FromQuery] DateOnly from, [FromQuery] DateOnly to, CancellationToken cancellationToken) =>
		Ok(await costs.GetMonthlyCostsAsync(from, to, cancellationToken));

	[HttpGet("mine")]
	public async Task<ActionResult<MyEquipmentDto>> Mine(CancellationToken cancellationToken) => Ok(await overview.MineAsync(cancellationToken));

	[HttpGet("people/{personId:guid}/equipment")]
	public async Task<ActionResult<MyEquipmentDto>> PersonEquipment(Guid personId, CancellationToken cancellationToken) =>
		Ok(await overview.PersonEquipmentAsync(personId, cancellationToken));

	// ---- Assets ----

	[HttpGet("assets")]
	[HasPermission(QuorumPermissions.Inventario.Ver)]
	public async Task<ActionResult<PagedResult<AssetListItemDto>>> Assets([FromQuery] AssetQuery query, CancellationToken cancellationToken) =>
		Ok(await assets.ListAsync(query, cancellationToken));

	[HttpGet("assets/{id:guid}")]
	[HasPermission(QuorumPermissions.Inventario.Ver)]
	public async Task<ActionResult<AssetDto>> Asset(Guid id, CancellationToken cancellationToken) => Ok(await assets.GetAsync(id, cancellationToken));

	[HttpPost("assets")]
	[HasPermission(QuorumPermissions.Inventario.Editar)]
	public async Task<ActionResult<AssetDto>> CreateAsset([FromBody] SaveAssetRequest request, CancellationToken cancellationToken)
	{
		var created = await assets.CreateAsync(request, cancellationToken);
		return CreatedAtAction(nameof(Asset), new { id = created.Id }, created);
	}

	[HttpPut("assets/{id:guid}")]
	[HasPermission(QuorumPermissions.Inventario.Editar)]
	public async Task<ActionResult<AssetDto>> UpdateAsset(Guid id, [FromBody] SaveAssetRequest request, CancellationToken cancellationToken) =>
		Ok(await assets.UpdateAsync(id, request, cancellationToken));

	[HttpDelete("assets/{id:guid}")]
	[HasPermission(QuorumPermissions.Inventario.Editar)]
	public async Task<IActionResult> DeleteAsset(Guid id, CancellationToken cancellationToken)
	{
		await assets.DeleteAsync(id, cancellationToken);
		return NoContent();
	}

	[HttpPost("assets/{id:guid}/assign")]
	[HasPermission(QuorumPermissions.Inventario.Editar)]
	public async Task<ActionResult<AssetDto>> Assign(Guid id, [FromBody] AssignAssetRequest request, CancellationToken cancellationToken) =>
		Ok(await assets.AssignAsync(id, request, cancellationToken));

	[HttpPost("assets/{id:guid}/return")]
	[HasPermission(QuorumPermissions.Inventario.Editar)]
	public async Task<ActionResult<AssetDto>> Return(Guid id, [FromBody] ReturnAssetRequest request, CancellationToken cancellationToken) =>
		Ok(await assets.ReturnAsync(id, request, cancellationToken));

	[HttpPost("assets/{id:guid}/status")]
	[HasPermission(QuorumPermissions.Inventario.Editar)]
	public async Task<ActionResult<AssetDto>> ChangeStatus(Guid id, [FromBody] ChangeAssetStatusRequest request, CancellationToken cancellationToken) =>
		Ok(await assets.ChangeStatusAsync(id, request, cancellationToken));

	[HttpPost("assets/{id:guid}/notes")]
	[HasPermission(QuorumPermissions.Inventario.Editar)]
	public async Task<ActionResult<AssetDto>> AddNote(Guid id, [FromBody] AddAssetNoteRequest request, CancellationToken cancellationToken) =>
		Ok(await assets.AddNoteAsync(id, request, cancellationToken));

	// ---- Software subscriptions ----

	[HttpGet("subscriptions")]
	[HasPermission(QuorumPermissions.Inventario.Ver)]
	public async Task<ActionResult<PagedResult<SubscriptionListItemDto>>> Subscriptions([FromQuery] SubscriptionQuery query, CancellationToken cancellationToken) =>
		Ok(await subscriptions.ListAsync(query, cancellationToken));

	[HttpGet("subscriptions/{id:guid}")]
	[HasPermission(QuorumPermissions.Inventario.Ver)]
	public async Task<ActionResult<SubscriptionDto>> Subscription(Guid id, CancellationToken cancellationToken) => Ok(await subscriptions.GetAsync(id, cancellationToken));

	[HttpPost("subscriptions")]
	[HasPermission(QuorumPermissions.Inventario.Editar)]
	public async Task<ActionResult<SubscriptionDto>> CreateSubscription([FromBody] SaveSubscriptionRequest request, CancellationToken cancellationToken)
	{
		var created = await subscriptions.CreateAsync(request, cancellationToken);
		return CreatedAtAction(nameof(Subscription), new { id = created.Id }, created);
	}

	[HttpPut("subscriptions/{id:guid}")]
	[HasPermission(QuorumPermissions.Inventario.Editar)]
	public async Task<ActionResult<SubscriptionDto>> UpdateSubscription(Guid id, [FromBody] SaveSubscriptionRequest request, CancellationToken cancellationToken) =>
		Ok(await subscriptions.UpdateAsync(id, request, cancellationToken));

	[HttpDelete("subscriptions/{id:guid}")]
	[HasPermission(QuorumPermissions.Inventario.Editar)]
	public async Task<IActionResult> DeleteSubscription(Guid id, CancellationToken cancellationToken)
	{
		await subscriptions.DeleteAsync(id, cancellationToken);
		return NoContent();
	}

	[HttpPost("subscriptions/{id:guid}/renew")]
	[HasPermission(QuorumPermissions.Inventario.Editar)]
	public async Task<ActionResult<SubscriptionDto>> Renew(Guid id, CancellationToken cancellationToken) => Ok(await subscriptions.RenewAsync(id, cancellationToken));

	[HttpPost("subscriptions/{id:guid}/seats")]
	[HasPermission(QuorumPermissions.Inventario.Editar)]
	public async Task<ActionResult<SubscriptionDto>> AssignSeat(Guid id, [FromBody] AssignSeatRequest request, CancellationToken cancellationToken) =>
		Ok(await subscriptions.AssignSeatAsync(id, request, cancellationToken));

	[HttpPost("subscriptions/{id:guid}/seats/{seatId:guid}/release")]
	[HasPermission(QuorumPermissions.Inventario.Editar)]
	public async Task<ActionResult<SubscriptionDto>> ReleaseSeat(Guid id, Guid seatId, [FromBody] ReleaseSeatRequest request, CancellationToken cancellationToken) =>
		Ok(await subscriptions.ReleaseSeatAsync(id, seatId, request, cancellationToken));
}
