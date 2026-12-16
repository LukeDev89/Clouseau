using FluentValidation;
using Quorum.Contracts.Comun;
using Quorum.Contracts.Errores;
using Quorum.Contracts.Inventario;
using Quorum.Model.Inventario;
using Quorum.Model.Personas;
using Quorum.Model.Seguridad;
using Quorum.Services.Notificaciones;
using Quorum.Services.Seguridad;

namespace Quorum.Services.Inventario;

/// <summary>Assets: catalog, assignment to people with history, status changes and timeline.</summary>
public interface IAssetService
{
	Task<PagedResult<AssetListItemDto>> ListAsync(AssetQuery query, CancellationToken cancellationToken = default);
	Task<AssetDto> GetAsync(Guid id, CancellationToken cancellationToken = default);
	Task<AssetDto> CreateAsync(SaveAssetRequest request, CancellationToken cancellationToken = default);
	Task<AssetDto> UpdateAsync(Guid id, SaveAssetRequest request, CancellationToken cancellationToken = default);
	Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
	Task<AssetDto> AssignAsync(Guid id, AssignAssetRequest request, CancellationToken cancellationToken = default);
	Task<AssetDto> ReturnAsync(Guid id, ReturnAssetRequest request, CancellationToken cancellationToken = default);
	Task<AssetDto> ChangeStatusAsync(Guid id, ChangeAssetStatusRequest request, CancellationToken cancellationToken = default);
	Task<AssetDto> AddNoteAsync(Guid id, AddAssetNoteRequest request, CancellationToken cancellationToken = default);
}

public sealed class SaveAssetRequestValidator : AbstractValidator<SaveAssetRequest>
{
	public SaveAssetRequestValidator()
	{
		RuleFor(x => x.Code).NotEmpty().MaximumLength(50);
		RuleFor(x => x.Type).IsInEnum();
		RuleFor(x => x.Brand).MaximumLength(100);
		RuleFor(x => x.Model).MaximumLength(100);
		RuleFor(x => x.SerialNumber).MaximumLength(100);
		RuleFor(x => x.Specs).MaximumLength(2000);
		RuleFor(x => x.Notes).MaximumLength(4000);
		RuleFor(x => x.PurchaseCost).GreaterThanOrEqualTo(0).When(x => x.PurchaseCost is not null);
		RuleFor(x => x.Currency).Must(Currencies.IsValid).WithMessage("Moneda inválida (código ISO de 3 letras).");
		RuleFor(x => x.UsefulLifeMonths).InclusiveBetween(1, 240);
	}
}

public sealed class AssignAssetRequestValidator : AbstractValidator<AssignAssetRequest>
{
	public AssignAssetRequestValidator()
	{
		RuleFor(x => x.PersonId).NotEmpty();
		RuleFor(x => x.Notes).MaximumLength(1000);
	}
}

public sealed class ReturnAssetRequestValidator : AbstractValidator<ReturnAssetRequest>
{
	public ReturnAssetRequestValidator()
	{
		RuleFor(x => x.Status).IsInEnum().NotEqual(AssetState.Assigned);
		RuleFor(x => x.Notes).MaximumLength(1000);
	}
}

public sealed class ChangeAssetStatusRequestValidator : AbstractValidator<ChangeAssetStatusRequest>
{
	public ChangeAssetStatusRequestValidator()
	{
		RuleFor(x => x.Status).IsInEnum();
		RuleFor(x => x.Notes).MaximumLength(1000);
	}
}

public sealed class AddAssetNoteRequestValidator : AbstractValidator<AddAssetNoteRequest>
{
	public AddAssetNoteRequestValidator() => RuleFor(x => x.Notes).NotEmpty().MaximumLength(2000);
}

public sealed class AssetService(QuorumDbContext db, ICurrentUser currentUser, INotifier notifier, IAuditLogger audit, TimeProvider clock) : IAssetService
{
	private DateOnly Today => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

	public async Task<PagedResult<AssetListItemDto>> ListAsync(AssetQuery query, CancellationToken cancellationToken = default)
	{
		var assets = db.Set<Asset>().AsNoTracking();
		if (query.Type is { } type)
		{
			var model = type.ToModel();
			assets = assets.Where(a => a.Type == model);
		}
		if (query.Status is { } status)
		{
			var model = status.ToModel();
			assets = assets.Where(a => a.Status == model);
		}
		if (query.PersonId is { } personId)
			assets = assets.Where(a => a.Assignments.Any(x => x.To == null && x.PersonId == personId));
		if (PagingExtensions.LikePattern(query.Search) is { } like)
			assets = assets.Where(a => EF.Functions.ILike(a.Code, like) || (a.Brand != null && EF.Functions.ILike(a.Brand, like))
				|| (a.Model != null && EF.Functions.ILike(a.Model, like)) || (a.SerialNumber != null && EF.Functions.ILike(a.SerialNumber, like))
				|| a.Assignments.Any(x => x.To == null && EF.Functions.ILike(x.Person.FirstName + " " + x.Person.LastName, like)));
		assets = (query.Sort ?? string.Empty).ToLowerInvariant() switch
		{
			"type" => query.Desc ? assets.OrderByDescending(a => a.Type).ThenBy(a => a.Code) : assets.OrderBy(a => a.Type).ThenBy(a => a.Code),
			"status" => query.Desc ? assets.OrderByDescending(a => a.Status).ThenBy(a => a.Code) : assets.OrderBy(a => a.Status).ThenBy(a => a.Code),
			"purchasedate" => query.Desc ? assets.OrderByDescending(a => a.PurchaseDate) : assets.OrderBy(a => a.PurchaseDate),
			_ => query.Desc ? assets.OrderByDescending(a => a.Code) : assets.OrderBy(a => a.Code),
		};
		var page = await assets.Select(a => new
			{
				a.Id, a.Code, a.Type, a.Brand, a.Model, a.SerialNumber, a.Status, a.PurchaseDate, a.PurchaseCost, a.Currency,
				Current = a.Assignments.Where(x => x.To == null).Select(x => new { x.PersonId, Name = x.Person.FirstName + " " + x.Person.LastName, x.From }).FirstOrDefault(),
			})
			.ToPagedResultAsync(query, cancellationToken);
		var items = page.Items.Select(a => new AssetListItemDto(a.Id, a.Code, a.Type.ToKind(), a.Brand, a.Model, a.SerialNumber, a.Status.ToState(),
			a.Current?.PersonId, a.Current?.Name, a.Current?.From, a.PurchaseDate, a.PurchaseCost, a.Currency)).ToList();
		return new PagedResult<AssetListItemDto>(items, page.Total, page.Page, page.PageSize);
	}

	public async Task<AssetDto> GetAsync(Guid id, CancellationToken cancellationToken = default)
	{
		var asset = await db.Set<Asset>().AsNoTracking()
			.Include(a => a.Assignments).ThenInclude(x => x.Person)
			.Include(a => a.Events).ThenInclude(e => e.Person)
			.AsSplitQuery()
			.FirstOrDefaultAsync(a => a.Id == id, cancellationToken) ?? throw new NotFoundException("No se encontró el activo.");
		var current = asset.Assignments.FirstOrDefault(x => x.To == null);
		var input = new AssetCostInput(asset.PurchaseCost, asset.Currency, asset.PurchaseDate, asset.UsefulLifeMonths);
		var monthly = asset.PurchaseCost is > 0 && asset.PurchaseDate is not null
			? Math.Round(asset.PurchaseCost.Value / Math.Max(1, asset.UsefulLifeMonths), 2, MidpointRounding.AwayFromZero)
			: (decimal?)null;
		return new AssetDto(
			asset.Id, asset.Code, asset.Type.ToKind(), asset.Brand, asset.Model, asset.SerialNumber, asset.Specs, asset.PurchaseDate, asset.PurchaseCost,
			asset.Currency, asset.UsefulLifeMonths, asset.Status.ToState(), asset.Notes, current?.PersonId, current?.Person.FullName, current?.From,
			monthly, InventoryCostCalculator.BookValue(input, Today),
			asset.Assignments.OrderByDescending(x => x.From).ThenByDescending(x => x.CreatedAt)
				.Select(x => new AssetAssignmentDto(x.Id, x.PersonId, x.Person.FullName, x.From, x.To, x.Notes)).ToList(),
			asset.Events.OrderByDescending(e => e.At).ThenByDescending(e => e.Id)
				.Select(e => new AssetEventDto(e.Id, e.At, e.Kind.ToDto(), e.Person?.FullName, e.Status?.ToState(), e.Notes, e.UserName)).ToList());
	}

	public async Task<AssetDto> CreateAsync(SaveAssetRequest request, CancellationToken cancellationToken = default)
	{
		var code = request.Code.Trim().ToUpperInvariant();
		await EnsureUniqueCodeAsync(null, code, cancellationToken);
		var asset = new Asset { Code = code, Status = AssetStatus.Available };
		Apply(asset, request);
		db.Add(asset);
		await AddEventAsync(asset.Id, AssetEventKind.Created, null, AssetStatus.Available, null, cancellationToken);
		await db.SaveChangesAsync(cancellationToken);
		return await GetAsync(asset.Id, cancellationToken);
	}

	public async Task<AssetDto> UpdateAsync(Guid id, SaveAssetRequest request, CancellationToken cancellationToken = default)
	{
		var asset = await FindAsync(id, cancellationToken);
		var code = request.Code.Trim().ToUpperInvariant();
		await EnsureUniqueCodeAsync(id, code, cancellationToken);
		asset.Code = code;
		Apply(asset, request);
		await AddEventAsync(id, AssetEventKind.Updated, null, null, null, cancellationToken);
		await db.SaveChangesAsync(cancellationToken);
		return await GetAsync(id, cancellationToken);
	}

	public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
	{
		var asset = await FindAsync(id, cancellationToken);
		if (await db.Set<AssetAssignment>().AnyAsync(x => x.AssetId == id, cancellationToken))
			throw new QuorumException(ErrorCodes.Inventory.AssetHasHistory, "El activo tiene asignaciones registradas: dalo de baja (estado Retirado) en lugar de eliminarlo.");
		db.Remove(asset);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(InventoryAuditActions.AssetDeleted, nameof(Asset), id.ToString(), new { asset.Code }, cancellationToken);
	}

	public async Task<AssetDto> AssignAsync(Guid id, AssignAssetRequest request, CancellationToken cancellationToken = default)
	{
		var asset = await db.Set<Asset>().Include(a => a.Assignments).FirstOrDefaultAsync(a => a.Id == id, cancellationToken)
			?? throw new NotFoundException("No se encontró el activo.");
		if (asset.Status != AssetStatus.Available || asset.Assignments.Any(x => x.To == null))
			throw new QuorumException(ErrorCodes.Inventory.AssetNotAvailable, "El activo no está disponible para asignar.");
		var person = await db.Set<Person>().AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.PersonId, cancellationToken)
			?? throw new NotFoundException("No se encontró la persona.");
		if (!person.IsActive)
			throw new QuorumException(ErrorCodes.Inventory.PersonInactive, "La persona está inactiva.", 400);
		var from = request.From == default ? Today : request.From;
		if (asset.Assignments.Any(x => x.To > from))
			throw new ValidationRuleException("La fecha de asignación es anterior a la última devolución.", ErrorCodes.Inventory.InvalidDate);

		db.Add(new AssetAssignment { AssetId = id, PersonId = person.Id, From = from, Notes = Clean(request.Notes) });
		asset.Status = AssetStatus.Assigned;
		await AddEventAsync(id, AssetEventKind.Assigned, person.Id, AssetStatus.Assigned, Clean(request.Notes), cancellationToken);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(InventoryAuditActions.AssetAssigned, nameof(Asset), id.ToString(), new { asset.Code, person.Id }, cancellationToken);

		var users = await db.Set<User>().AsNoTracking().Where(u => u.IsActive && u.PersonId == person.Id && u.Id != currentUser.UserId).Select(u => u.Id).ToListAsync(cancellationToken);
		await notifier.NotifyAsync(users, new NotificationMessage(InventoryNotificationKinds.AssetAssigned,
			$"Se te asignó el equipo {asset.Code}", string.Join(" ", new[] { asset.Brand, asset.Model }.Where(s => !string.IsNullOrWhiteSpace(s))),
			"/inventario/my-equipment"), cancellationToken);
		return await GetAsync(id, cancellationToken);
	}

	public async Task<AssetDto> ReturnAsync(Guid id, ReturnAssetRequest request, CancellationToken cancellationToken = default)
	{
		var asset = await db.Set<Asset>().Include(a => a.Assignments).FirstOrDefaultAsync(a => a.Id == id, cancellationToken)
			?? throw new NotFoundException("No se encontró el activo.");
		var current = asset.Assignments.FirstOrDefault(x => x.To == null)
			?? throw new QuorumException(ErrorCodes.Inventory.AssetNotAssigned, "El activo no está asignado.");
		if (request.Status == AssetState.Assigned)
			throw new ValidationRuleException("Elegí el estado en que queda el activo.", ErrorCodes.Inventory.InvalidStatus);
		var date = request.Date == default ? Today : request.Date;
		if (date < current.From)
			throw new ValidationRuleException("La devolución no puede ser anterior a la asignación.", ErrorCodes.Inventory.InvalidDate);
		current.To = date;
		asset.Status = request.Status.ToModel();
		await AddEventAsync(id, AssetEventKind.Returned, current.PersonId, asset.Status, Clean(request.Notes), cancellationToken);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(InventoryAuditActions.AssetReturned, nameof(Asset), id.ToString(), new { asset.Code, current.PersonId, asset.Status }, cancellationToken);
		return await GetAsync(id, cancellationToken);
	}

	public async Task<AssetDto> ChangeStatusAsync(Guid id, ChangeAssetStatusRequest request, CancellationToken cancellationToken = default)
	{
		if (request.Status == AssetState.Assigned)
			throw new ValidationRuleException("Para asignar el activo usá la acción Asignar.", ErrorCodes.Inventory.InvalidStatus);
		var asset = await db.Set<Asset>().Include(a => a.Assignments).FirstOrDefaultAsync(a => a.Id == id, cancellationToken)
			?? throw new NotFoundException("No se encontró el activo.");
		var status = request.Status.ToModel();
		if (status == asset.Status)
			return await GetAsync(id, cancellationToken);
		// Leaving the person (repair, lost, retired) closes the open assignment.
		if (asset.Assignments.FirstOrDefault(x => x.To == null) is { } current)
		{
			current.To = Today < current.From ? current.From : Today;
			await AddEventAsync(id, AssetEventKind.Returned, current.PersonId, status, null, cancellationToken);
		}
		asset.Status = status;
		await AddEventAsync(id, AssetEventKind.StatusChanged, null, status, Clean(request.Notes), cancellationToken);
		await db.SaveChangesAsync(cancellationToken);
		return await GetAsync(id, cancellationToken);
	}

	public async Task<AssetDto> AddNoteAsync(Guid id, AddAssetNoteRequest request, CancellationToken cancellationToken = default)
	{
		await FindAsync(id, cancellationToken);
		await AddEventAsync(id, AssetEventKind.Note, null, null, request.Notes.Trim(), cancellationToken);
		await db.SaveChangesAsync(cancellationToken);
		return await GetAsync(id, cancellationToken);
	}

	private string? _userName;

	private async Task AddEventAsync(Guid assetId, AssetEventKind kind, Guid? personId, AssetStatus? status, string? notes, CancellationToken cancellationToken)
	{
		if (_userName is null && currentUser.UserId is { } userId)
			_userName = await db.Set<User>().AsNoTracking().Where(u => u.Id == userId).Select(u => u.DisplayName).FirstOrDefaultAsync(cancellationToken);
		db.Add(new AssetEvent
		{
			AssetId = assetId,
			At = clock.GetUtcNow(),
			Kind = kind,
			PersonId = personId,
			Status = status,
			Notes = notes,
			UserId = currentUser.UserId,
			UserName = _userName ?? currentUser.UserName,
		});
	}

	private async Task EnsureUniqueCodeAsync(Guid? id, string code, CancellationToken cancellationToken)
	{
		if (await db.Set<Asset>().AnyAsync(a => a.Id != id && a.Code.ToUpper() == code, cancellationToken))
			throw new QuorumException(ErrorCodes.Inventory.DuplicateCode, $"Ya existe un activo con el código {code}.", 409, code);
	}

	private async Task<Asset> FindAsync(Guid id, CancellationToken cancellationToken) =>
		await db.Set<Asset>().FirstOrDefaultAsync(a => a.Id == id, cancellationToken) ?? throw new NotFoundException("No se encontró el activo.");

	private static void Apply(Asset asset, SaveAssetRequest request)
	{
		asset.Type = request.Type.ToModel();
		asset.Brand = Clean(request.Brand);
		asset.Model = Clean(request.Model);
		asset.SerialNumber = Clean(request.SerialNumber);
		asset.Specs = Clean(request.Specs);
		asset.PurchaseDate = request.PurchaseDate;
		asset.PurchaseCost = request.PurchaseCost;
		asset.Currency = request.Currency.Trim().ToUpperInvariant();
		asset.UsefulLifeMonths = request.UsefulLifeMonths;
		asset.Notes = Clean(request.Notes);
	}

	private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
