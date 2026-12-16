using Quorum.Contracts.Inventario;
using Quorum.Contracts.Seguridad;
using Quorum.Model.Inventario;
using Quorum.Model.Personas;
using Quorum.Services.Seguridad;

namespace Quorum.Services.Inventario;

/// <summary>Inventory summary (KPIs) and the equipment assigned to a person ("Mis equipos").</summary>
public interface IInventoryOverviewService
{
	Task<InventorySummaryDto> SummaryAsync(CancellationToken cancellationToken = default);
	Task<MyEquipmentDto> MineAsync(CancellationToken cancellationToken = default);
	Task<MyEquipmentDto> PersonEquipmentAsync(Guid personId, CancellationToken cancellationToken = default);
}

public sealed class InventoryOverviewService(
	QuorumDbContext db,
	ICurrentUser currentUser,
	IVisibilityService visibility,
	IInventoryCostService costs,
	TimeProvider clock) : IInventoryOverviewService
{
	private DateOnly Today => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

	public async Task<InventorySummaryDto> SummaryAsync(CancellationToken cancellationToken = default)
	{
		var today = Today;
		var byStatus = await db.Set<Asset>().AsNoTracking().GroupBy(a => a.Status).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(cancellationToken);
		int Count(AssetStatus s) => byStatus.FirstOrDefault(x => x.Key == s)?.Count ?? 0;
		var limit = today.AddDays(InventoryRules.RenewalWarningDays);
		var subs = await db.Set<SoftwareSubscription>().AsNoTracking().Where(s => s.EndDate == null || s.EndDate >= today)
			.Select(s => new { s.Seats, Used = s.Assignments.Count(a => a.To == null), Soon = s.RenewalDate != null && s.RenewalDate <= limit })
			.ToListAsync(cancellationToken);
		var month = await costs.GetMonthlyCostsAsync(today, today, cancellationToken);
		return new InventorySummaryDto(
			byStatus.Where(x => x.Key != AssetStatus.Retired).Sum(x => x.Count), Count(AssetStatus.Assigned), Count(AssetStatus.Available), Count(AssetStatus.Repair),
			subs.Count, subs.Sum(s => s.Used), subs.Sum(s => s.Seats), subs.Count(s => s.Soon), month);
	}

	public Task<MyEquipmentDto> MineAsync(CancellationToken cancellationToken = default) =>
		currentUser.PersonId is { } me ? LoadAsync(me, cancellationToken) : Task.FromResult(new MyEquipmentDto(null, null, [], []));

	public async Task<MyEquipmentDto> PersonEquipmentAsync(Guid personId, CancellationToken cancellationToken = default)
	{
		// Inventory staff see anybody; a manager sees the equipment of their people; everybody sees their own.
		if (!currentUser.IsAdministrator && !currentUser.HasPermission(QuorumPermissions.Inventario.Ver) && !await visibility.CanSeeAsync(personId, cancellationToken))
			throw new ForbiddenException("No podés ver el equipamiento de esta persona.");
		return await LoadAsync(personId, cancellationToken);
	}

	private async Task<MyEquipmentDto> LoadAsync(Guid personId, CancellationToken cancellationToken)
	{
		var name = await db.Set<Person>().AsNoTracking().Where(p => p.Id == personId).Select(p => p.FirstName + " " + p.LastName).FirstOrDefaultAsync(cancellationToken)
			?? throw new NotFoundException("No se encontró la persona.");
		var assets = await db.Set<AssetAssignment>().AsNoTracking().Where(a => a.PersonId == personId && a.To == null)
			.OrderBy(a => a.Asset.Type).ThenBy(a => a.Asset.Code)
			.Select(a => new { a.Asset.Id, a.Asset.Code, a.Asset.Type, a.Asset.Brand, a.Asset.Model, a.Asset.SerialNumber, a.Asset.Specs, a.From })
			.ToListAsync(cancellationToken);
		var today = Today;
		var subs = await db.Set<SoftwareSubscriptionAssignment>().AsNoTracking()
			.Where(a => a.PersonId == personId && a.To == null && (a.Subscription.EndDate == null || a.Subscription.EndDate >= today))
			.OrderBy(a => a.Subscription.Name)
			.Select(a => new MySubscriptionDto(a.Subscription.Id, a.Subscription.Name, a.Subscription.Vendor, a.From, a.Subscription.RenewalDate))
			.ToListAsync(cancellationToken);
		return new MyEquipmentDto(personId, name,
			assets.Select(a => new MyAssetDto(a.Id, a.Code, a.Type.ToKind(), a.Brand, a.Model, a.SerialNumber, a.Specs, a.From)).ToList(), subs);
	}
}
