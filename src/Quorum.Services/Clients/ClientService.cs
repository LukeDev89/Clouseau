using FluentValidation;
using Quorum.Contracts.Clients;
using Quorum.Contracts.Common;
using Quorum.Contracts.Errors;
using Quorum.Contracts.Security;
using Quorum.Model.Clients;
using Quorum.Model.People;
using Quorum.Model.Projects;
using Quorum.Services.People;
using Quorum.Services.Security;
using Quorum.Services.Common;

namespace Quorum.Services.Clients;

public static class ClientAuditActions
{
	public const string ClientSaved = "clients.saved";
	public const string ClientDeleted = "clients.deleted";
	public const string ContactSaved = "clients.contactSaved";
	public const string ContactDeleted = "clients.contactDeleted";
	public const string ContractSaved = "contracts.saved";
	public const string ContractDeleted = "contracts.deleted";
	public const string RateSaved = "contracts.rateSaved";
	public const string RateDeleted = "contracts.rateDeleted";
}

public interface IClientService
{
	Task<PagedResult<ClientListItemDto>> ListAsync(ClientQuery query, CancellationToken cancellationToken = default);
	Task<IReadOnlyList<LookupItem>> LookupAsync(string? search, CancellationToken cancellationToken = default);
	Task<ClientDto> GetAsync(Guid id, CancellationToken cancellationToken = default);
	Task<ClientDto> SaveAsync(Guid? id, SaveClientRequest request, CancellationToken cancellationToken = default);
	Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
	Task<ClientContactDto> SaveContactAsync(Guid clientId, Guid? contactId, SaveContactRequest request, CancellationToken cancellationToken = default);
	Task DeleteContactAsync(Guid clientId, Guid contactId, CancellationToken cancellationToken = default);
	Task<IReadOnlyList<LookupItem>> ContractLookupAsync(Guid clientId, bool includeInactive, CancellationToken cancellationToken = default);
	Task<ContractDto> GetContractAsync(Guid contractId, CancellationToken cancellationToken = default);
	Task<ContractDto> CreateContractAsync(Guid clientId, SaveContractRequest request, CancellationToken cancellationToken = default);
	Task<ContractDto> UpdateContractAsync(Guid contractId, SaveContractRequest request, CancellationToken cancellationToken = default);
	Task DeleteContractAsync(Guid contractId, CancellationToken cancellationToken = default);
	Task<ContractRateDto> SaveRateAsync(Guid contractId, Guid? rateId, SaveContractRateRequest request, CancellationToken cancellationToken = default);
	Task DeleteRateAsync(Guid contractId, Guid rateId, CancellationToken cancellationToken = default);
}

public sealed class SaveClientRequestValidator : AbstractValidator<SaveClientRequest>
{
	public SaveClientRequestValidator()
	{
		RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
		RuleFor(x => x.TaxId).MaximumLength(20);
		RuleFor(x => x.Industry).MaximumLength(100);
		RuleFor(x => x.Notes).MaximumLength(4000);
	}
}

public sealed class SaveContactRequestValidator : AbstractValidator<SaveContactRequest>
{
	public SaveContactRequestValidator()
	{
		RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
		RuleFor(x => x.Email).EmailAddress().MaximumLength(200).When(x => !string.IsNullOrWhiteSpace(x.Email));
		RuleFor(x => x.Email).NotEmpty().When(x => x.ReceivesServiceReport).WithError(ErrorCodes.Input.ContactEmailRequired);
		RuleFor(x => x.Phone).MaximumLength(50);
		RuleFor(x => x.Role).MaximumLength(100);
	}
}

/// <summary>Contract rules: dates in order, valid currency, non-negative figures and the amount that each billing mode needs.</summary>
public sealed class SaveContractRequestValidator : AbstractValidator<SaveContractRequest>
{
	public SaveContractRequestValidator()
	{
		RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
		RuleFor(x => x.Code).MaximumLength(50);
		RuleFor(x => x.StartDate).NotEqual(default(DateOnly));
		RuleFor(x => x.EndDate).GreaterThanOrEqualTo(x => x.StartDate).When(x => x.EndDate is not null).WithError(ErrorCodes.Input.EndBeforeStart);
		RuleFor(x => x.BillingMode).Must(m => BillingModes.All.Contains(m)).WithError(ErrorCodes.Input.InvalidBillingMode);
		RuleFor(x => x.Currency).Must(Currencies.IsValid).WithError(ErrorCodes.Input.InvalidCurrency);
		RuleFor(x => x.MonthlyHours).GreaterThanOrEqualTo(0).When(x => x.MonthlyHours is not null);
		RuleFor(x => x.TotalHours).GreaterThanOrEqualTo(0).When(x => x.TotalHours is not null);
		RuleFor(x => x.FixedAmount).NotNull().GreaterThan(0).When(x => x.BillingMode == BillingModes.FixedPrice)
			.WithError(ErrorCodes.Input.FixedPriceAmountRequired);
		RuleFor(x => x.MonthlyFee).NotNull().GreaterThan(0).When(x => x.BillingMode == BillingModes.Retainer)
			.WithError(ErrorCodes.Input.RetainerFeeRequired);
		RuleFor(x => x.FixedAmount).GreaterThanOrEqualTo(0).When(x => x.FixedAmount is not null);
		RuleFor(x => x.MonthlyFee).GreaterThanOrEqualTo(0).When(x => x.MonthlyFee is not null);
	}
}

public sealed class SaveContractRateRequestValidator : AbstractValidator<SaveContractRateRequest>
{
	public SaveContractRateRequestValidator()
	{
		RuleFor(x => x.HourlyRate).GreaterThanOrEqualTo(0);
		RuleFor(x => x.JobRoleId).NotNull().When(x => x.SeniorityId is not null).WithError(ErrorCodes.Input.SeniorityRateRoleRequired);
	}
}

/// <summary>
/// Clients, contacts, contracts and rates. Clients follow the projects: with Projects.ViewAll (Management, Finance) every client; otherwise
/// only the clients of the projects the user reaches (VisibleScope.ProjectIds). Whoever keeps the client catalog (Clients.Edit) sees every
/// client. Any other client or contract is 404, also for editing.
/// </summary>
public sealed class ClientService(QuorumDbContext db, ICurrentUser currentUser, IVisibilityService visibility, IAuditLogger audit) : IClientService
{
	private async Task<IQueryable<Client>> VisibleClientsAsync(CancellationToken cancellationToken)
	{
		var scope = await visibility.GetScopeAsync(cancellationToken);
		var clients = db.Set<Client>().AsNoTracking();
		if (scope.SeesAllProjects || currentUser.HasPermission(QuorumPermissions.Clients.Edit))
			return clients;
		var ids = scope.ProjectIds.ToList();
		return clients.Where(c => db.Set<Project>().Any(p => p.ClientId == c.Id && ids.Contains(p.Id)));
	}

	private async Task EnsureClientAsync(Guid clientId, CancellationToken cancellationToken)
	{
		if (!await (await VisibleClientsAsync(cancellationToken)).AnyAsync(c => c.Id == clientId, cancellationToken))
			throw ClientNotFound();
	}

	private async Task EnsureContractAsync(Guid contractId, CancellationToken cancellationToken)
	{
		var clientId = await db.Set<Contract>().AsNoTracking().Where(k => k.Id == contractId).Select(k => (Guid?)k.ClientId).FirstOrDefaultAsync(cancellationToken)
			?? throw ContractNotFound();
		if (!await (await VisibleClientsAsync(cancellationToken)).AnyAsync(c => c.Id == clientId, cancellationToken))
			throw ContractNotFound();
	}

	public async Task<PagedResult<ClientListItemDto>> ListAsync(ClientQuery query, CancellationToken cancellationToken = default)
	{
		var clients = await VisibleClientsAsync(cancellationToken);
		if (query.Active is { } active)
			clients = clients.Where(c => c.IsActive == active);
		if (PagingExtensions.LikePattern(query.Search) is { } like)
			clients = clients.Where(c => EF.Functions.ILike(c.Name, like) || (c.TaxId != null && EF.Functions.ILike(c.TaxId, like))
				|| (c.Industry != null && EF.Functions.ILike(c.Industry, like)));
		clients = (query.Sort, query.Desc) switch
		{
			("Industry", false) => clients.OrderBy(c => c.Industry).ThenBy(c => c.Name),
			("Industry", true) => clients.OrderByDescending(c => c.Industry).ThenBy(c => c.Name),
			(_, true) => clients.OrderByDescending(c => c.Name),
			_ => clients.OrderBy(c => c.Name),
		};
		return await clients
			.Select(c => new ClientListItemDto(c.Id, c.Name, c.TaxId, c.Industry, c.IsActive, c.Contacts.Count, c.Contracts.Count(k => k.IsActive),
				db.Set<Project>().Count(p => p.ClientId == c.Id)))
			.ToPagedResultAsync(query, cancellationToken);
	}

	public async Task<IReadOnlyList<LookupItem>> LookupAsync(string? search, CancellationToken cancellationToken = default)
	{
		var clients = (await VisibleClientsAsync(cancellationToken)).Where(c => c.IsActive);
		if (PagingExtensions.LikePattern(search) is { } like)
			clients = clients.Where(c => EF.Functions.ILike(c.Name, like));
		return await clients.OrderBy(c => c.Name).Take(50).Select(c => new LookupItem(c.Id, c.Name, c.Industry)).ToListAsync(cancellationToken);
	}

	public async Task<ClientDto> GetAsync(Guid id, CancellationToken cancellationToken = default)
	{
		var client = await (await VisibleClientsAsync(cancellationToken)).Include(c => c.Contacts).FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
			?? throw ClientNotFound();
		var contracts = await db.Set<Contract>().AsNoTracking().Where(k => k.ClientId == id)
			.OrderByDescending(k => k.IsActive).ThenByDescending(k => k.StartDate)
			.Select(k => new
			{
				k.Id, k.Name, k.Code, k.BillingMode, k.Currency, k.StartDate, k.EndDate, k.MonthlyHours, k.TotalHours, k.FixedAmount, k.MonthlyFee, k.IsActive,
				Rates = k.Rates.Count,
				Projects = db.Set<Project>().Count(p => p.ContractId == k.Id),
			})
			.ToListAsync(cancellationToken);
		return new ClientDto
		{
			Id = client.Id,
			Name = client.Name,
			TaxId = client.TaxId,
			Industry = client.Industry,
			IsActive = client.IsActive,
			Notes = client.Notes,
			Contacts = client.Contacts.OrderBy(c => c.Name).Select(ToDto).ToList(),
			Contracts = contracts.Select(k => new ContractListItemDto(k.Id, k.Name, k.Code, k.BillingMode.ToString(), k.Currency, k.StartDate, k.EndDate,
				k.MonthlyHours, k.TotalHours, k.FixedAmount, k.MonthlyFee, k.IsActive, k.Rates, k.Projects)).ToList(),
		};
	}

	public async Task<ClientDto> SaveAsync(Guid? id, SaveClientRequest request, CancellationToken cancellationToken = default)
	{
		if (id is { } visible)
			await EnsureClientAsync(visible, cancellationToken);
		var name = request.Name.Trim();
		if (await db.Set<Client>().AnyAsync(c => c.Id != id && c.Name.ToLower() == name.ToLower(), cancellationToken))
			throw new QuorumException(ErrorCodes.Clients.DuplicateName);
		var client = id is { } existing
			? await db.Set<Client>().FirstOrDefaultAsync(c => c.Id == existing, cancellationToken) ?? throw ClientNotFound()
			: db.Add(new Client()).Entity;
		client.Name = name;
		client.TaxId = PersonService.Clean(request.TaxId);
		client.Industry = PersonService.Clean(request.Industry);
		client.IsActive = request.IsActive;
		client.Notes = PersonService.Clean(request.Notes);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(ClientAuditActions.ClientSaved, nameof(Client), client.Id.ToString(), request, cancellationToken);
		return await GetAsync(client.Id, cancellationToken);
	}

	public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
	{
		await EnsureClientAsync(id, cancellationToken);
		var client = await db.Set<Client>().FirstOrDefaultAsync(c => c.Id == id, cancellationToken) ?? throw ClientNotFound();
		if (await db.Set<Contract>().AnyAsync(k => k.ClientId == id, cancellationToken) || await db.Set<Project>().AnyAsync(p => p.ClientId == id, cancellationToken))
			throw new QuorumException(ErrorCodes.Clients.InUse);
		db.Remove(client);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(ClientAuditActions.ClientDeleted, nameof(Client), id.ToString(), new { client.Name }, cancellationToken);
	}

	public async Task<ClientContactDto> SaveContactAsync(Guid clientId, Guid? contactId, SaveContactRequest request, CancellationToken cancellationToken = default)
	{
		await EnsureClientAsync(clientId, cancellationToken);
		var contact = contactId is { } existing
			? await db.Set<ClientContact>().FirstOrDefaultAsync(c => c.Id == existing && c.ClientId == clientId, cancellationToken) ?? throw new NotFoundException()
			: db.Add(new ClientContact { ClientId = clientId }).Entity;
		contact.Name = request.Name.Trim();
		contact.Email = PersonService.Clean(request.Email);
		contact.Phone = PersonService.Clean(request.Phone);
		contact.Role = PersonService.Clean(request.Role);
		contact.ReceivesServiceReport = request.ReceivesServiceReport;
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(ClientAuditActions.ContactSaved, nameof(ClientContact), contact.Id.ToString(), new { clientId, request.Name, request.ReceivesServiceReport }, cancellationToken);
		return ToDto(contact);
	}

	public async Task DeleteContactAsync(Guid clientId, Guid contactId, CancellationToken cancellationToken = default)
	{
		await EnsureClientAsync(clientId, cancellationToken);
		var contact = await db.Set<ClientContact>().FirstOrDefaultAsync(c => c.Id == contactId && c.ClientId == clientId, cancellationToken)
			?? throw new NotFoundException();
		db.Remove(contact);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(ClientAuditActions.ContactDeleted, nameof(ClientContact), contactId.ToString(), new { clientId, contact.Name }, cancellationToken);
	}

	public async Task<IReadOnlyList<LookupItem>> ContractLookupAsync(Guid clientId, bool includeInactive, CancellationToken cancellationToken = default)
	{
		await EnsureClientAsync(clientId, cancellationToken);
		var contracts = db.Set<Contract>().AsNoTracking().Where(k => k.ClientId == clientId);
		if (!includeInactive)
			contracts = contracts.Where(k => k.IsActive);
		var rows = await contracts.OrderByDescending(k => k.StartDate).Select(k => new { k.Id, k.Name, k.Code, k.BillingMode }).ToListAsync(cancellationToken);
		return rows.Select(k => new LookupItem(k.Id, k.Code is null ? k.Name : $"{k.Code} · {k.Name}", k.BillingMode.ToString())).ToList();
	}

	public async Task<ContractDto> GetContractAsync(Guid contractId, CancellationToken cancellationToken = default)
	{
		await EnsureContractAsync(contractId, cancellationToken);
		var contract = await db.Set<Contract>().AsNoTracking().Include(k => k.Client)
			.Include(k => k.Rates).ThenInclude(r => r.JobRole)
			.Include(k => k.Rates).ThenInclude(r => r.Seniority)
			.AsSplitQuery()
			.FirstOrDefaultAsync(k => k.Id == contractId, cancellationToken) ?? throw ContractNotFound();
		return new ContractDto
		{
			Id = contract.Id,
			ClientId = contract.ClientId,
			ClientName = contract.Client.Name,
			Name = contract.Name,
			Code = contract.Code,
			StartDate = contract.StartDate,
			EndDate = contract.EndDate,
			BillingMode = contract.BillingMode.ToString(),
			Currency = contract.Currency,
			MonthlyHours = contract.MonthlyHours,
			TotalHours = contract.TotalHours,
			FixedAmount = contract.FixedAmount,
			MonthlyFee = contract.MonthlyFee,
			IsActive = contract.IsActive,
			Rates = contract.Rates
				.OrderBy(r => r.JobRole == null ? int.MaxValue : r.JobRole.Hierarchy).ThenBy(r => r.JobRole?.Name).ThenBy(r => r.Seniority == null ? -1 : r.Seniority.Order)
				.Select(ToDto).ToList(),
		};
	}

	public async Task<ContractDto> CreateContractAsync(Guid clientId, SaveContractRequest request, CancellationToken cancellationToken = default)
	{
		await EnsureClientAsync(clientId, cancellationToken);
		var contract = db.Add(new Contract { ClientId = clientId }).Entity;
		Apply(contract, request);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(ClientAuditActions.ContractSaved, nameof(Contract), contract.Id.ToString(), request, cancellationToken);
		return await GetContractAsync(contract.Id, cancellationToken);
	}

	public async Task<ContractDto> UpdateContractAsync(Guid contractId, SaveContractRequest request, CancellationToken cancellationToken = default)
	{
		await EnsureContractAsync(contractId, cancellationToken);
		var contract = await db.Set<Contract>().FirstOrDefaultAsync(k => k.Id == contractId, cancellationToken) ?? throw ContractNotFound();
		Apply(contract, request);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(ClientAuditActions.ContractSaved, nameof(Contract), contract.Id.ToString(), request, cancellationToken);
		return await GetContractAsync(contract.Id, cancellationToken);
	}

	private static void Apply(Contract contract, SaveContractRequest request)
	{
		var mode = Enum.Parse<BillingMode>(request.BillingMode);
		contract.Name = request.Name.Trim();
		contract.Code = PersonService.Clean(request.Code);
		contract.StartDate = request.StartDate;
		contract.EndDate = request.EndDate;
		contract.BillingMode = mode;
		contract.Currency = request.Currency.ToUpperInvariant();
		contract.MonthlyHours = request.MonthlyHours;
		contract.TotalHours = request.TotalHours;
		// Each mode keeps only the amount that applies to it.
		contract.FixedAmount = mode == BillingMode.FixedPrice ? request.FixedAmount : null;
		contract.MonthlyFee = mode == BillingMode.Retainer ? request.MonthlyFee : null;
		contract.IsActive = request.IsActive;
	}

	public async Task DeleteContractAsync(Guid contractId, CancellationToken cancellationToken = default)
	{
		await EnsureContractAsync(contractId, cancellationToken);
		var contract = await db.Set<Contract>().FirstOrDefaultAsync(k => k.Id == contractId, cancellationToken) ?? throw ContractNotFound();
		if (await db.Set<Project>().AnyAsync(p => p.ContractId == contractId, cancellationToken))
			throw new QuorumException(ErrorCodes.Clients.ContractInUse);
		db.Remove(contract);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(ClientAuditActions.ContractDeleted, nameof(Contract), contractId.ToString(), new { contract.Name, contract.ClientId }, cancellationToken);
	}

	public async Task<ContractRateDto> SaveRateAsync(Guid contractId, Guid? rateId, SaveContractRateRequest request, CancellationToken cancellationToken = default)
	{
		await EnsureContractAsync(contractId, cancellationToken);
		if (request.JobRoleId is { } roleId && !await db.Set<JobRole>().AnyAsync(r => r.Id == roleId, cancellationToken))
			throw new ValidationRuleException();
		if (request.SeniorityId is { } seniorityId && !await db.Set<Seniority>().AnyAsync(s => s.Id == seniorityId, cancellationToken))
			throw new ValidationRuleException();
		if (await db.Set<ContractRate>().AnyAsync(r => r.ContractId == contractId && r.Id != rateId && r.JobRoleId == request.JobRoleId && r.SeniorityId == request.SeniorityId, cancellationToken))
			throw new QuorumException(ErrorCodes.Clients.DuplicateRate);

		var rate = rateId is { } existing
			? await db.Set<ContractRate>().FirstOrDefaultAsync(r => r.Id == existing && r.ContractId == contractId, cancellationToken) ?? throw new NotFoundException()
			: db.Add(new ContractRate { ContractId = contractId }).Entity;
		rate.JobRoleId = request.JobRoleId;
		rate.SeniorityId = request.SeniorityId;
		rate.HourlyRate = request.HourlyRate;
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(ClientAuditActions.RateSaved, nameof(ContractRate), rate.Id.ToString(), new { contractId, request.JobRoleId, request.SeniorityId, request.HourlyRate }, cancellationToken);
		return (await GetContractAsync(contractId, cancellationToken)).Rates.First(r => r.Id == rate.Id);
	}

	public async Task DeleteRateAsync(Guid contractId, Guid rateId, CancellationToken cancellationToken = default)
	{
		await EnsureContractAsync(contractId, cancellationToken);
		var rate = await db.Set<ContractRate>().FirstOrDefaultAsync(r => r.Id == rateId && r.ContractId == contractId, cancellationToken)
			?? throw new NotFoundException();
		db.Remove(rate);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(ClientAuditActions.RateDeleted, nameof(ContractRate), rateId.ToString(), new { contractId, rate.HourlyRate }, cancellationToken);
	}

	private static ClientContactDto ToDto(ClientContact c) => new(c.Id, c.Name, c.Email, c.Phone, c.Role, c.ReceivesServiceReport);

	private static ContractRateDto ToDto(ContractRate r) => new(r.Id, r.JobRoleId, r.JobRole?.Name, r.SeniorityId, r.Seniority?.Name, r.HourlyRate);

	private static NotFoundException ClientNotFound() => new();

	private static NotFoundException ContractNotFound() => new();
}

/// <summary>Sale rate of an hour (T&amp;M): assignment override &gt; contract rate by (role, seniority) &gt; by role &gt; 0. Used by reports.</summary>
public static class SaleRateRules
{
	public static decimal Resolve(decimal? billRateOverride, Guid? jobRoleId, Guid? seniorityId, IEnumerable<(Guid? JobRoleId, Guid? SeniorityId, decimal HourlyRate)> rates)
	{
		if (billRateOverride is { } over)
			return over;
		var list = rates.ToList();
		if (jobRoleId is null)
			return 0m;
		if (seniorityId is not null
			&& list.Where(r => r.JobRoleId == jobRoleId && r.SeniorityId == seniorityId).Select(r => (decimal?)r.HourlyRate).FirstOrDefault() is { } exact)
			return exact;
		if (list.Where(r => r.JobRoleId == jobRoleId && r.SeniorityId == null).Select(r => (decimal?)r.HourlyRate).FirstOrDefault() is { } byRole)
			return byRole;
		return 0m;
	}
}
