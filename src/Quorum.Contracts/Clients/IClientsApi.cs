using Quorum.Contracts.Common;
using Refit;

namespace Quorum.Contracts.Clients;

/// <summary>
/// API of the Clients module (routes under /api/clients): clients, contacts, contracts and sale rates.
/// </summary>
[QuorumApi]
public interface IClientsApi
{
	[Get("/api/clients")]
	Task<PagedResult<ClientListItemDto>> ListAsync([Query] ClientQuery query, CancellationToken cancellationToken = default);

	/// <summary>Light search for selectors (project form). Also available with Projects.Edit.</summary>
	[Get("/api/clients/lookup")]
	Task<IReadOnlyList<LookupItem>> LookupAsync([Query] string? search = null, CancellationToken cancellationToken = default);

	[Get("/api/clients/{id}")]
	Task<ClientDto> GetAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/clients")]
	Task<ClientDto> CreateAsync([Body] SaveClientRequest request, CancellationToken cancellationToken = default);

	[Put("/api/clients/{id}")]
	Task<ClientDto> UpdateAsync(Guid id, [Body] SaveClientRequest request, CancellationToken cancellationToken = default);

	[Delete("/api/clients/{id}")]
	Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/clients/{id}/contacts")]
	Task<ClientContactDto> AddContactAsync(Guid id, [Body] SaveContactRequest request, CancellationToken cancellationToken = default);

	[Put("/api/clients/{id}/contacts/{contactId}")]
	Task<ClientContactDto> UpdateContactAsync(Guid id, Guid contactId, [Body] SaveContactRequest request, CancellationToken cancellationToken = default);

	[Delete("/api/clients/{id}/contacts/{contactId}")]
	Task DeleteContactAsync(Guid id, Guid contactId, CancellationToken cancellationToken = default);

	/// <summary>Contracts of a client for selectors (active only unless <paramref name="includeInactive"/>).</summary>
	[Get("/api/clients/{id}/contracts/lookup")]
	Task<IReadOnlyList<LookupItem>> ContractLookupAsync(Guid id, [Query] bool includeInactive = false, CancellationToken cancellationToken = default);

	[Post("/api/clients/{id}/contracts")]
	Task<ContractDto> CreateContractAsync(Guid id, [Body] SaveContractRequest request, CancellationToken cancellationToken = default);

	[Get("/api/clients/contracts/{contractId}")]
	Task<ContractDto> GetContractAsync(Guid contractId, CancellationToken cancellationToken = default);

	[Put("/api/clients/contracts/{contractId}")]
	Task<ContractDto> UpdateContractAsync(Guid contractId, [Body] SaveContractRequest request, CancellationToken cancellationToken = default);

	[Delete("/api/clients/contracts/{contractId}")]
	Task DeleteContractAsync(Guid contractId, CancellationToken cancellationToken = default);

	[Post("/api/clients/contracts/{contractId}/rates")]
	Task<ContractRateDto> AddRateAsync(Guid contractId, [Body] SaveContractRateRequest request, CancellationToken cancellationToken = default);

	[Put("/api/clients/contracts/{contractId}/rates/{rateId}")]
	Task<ContractRateDto> UpdateRateAsync(Guid contractId, Guid rateId, [Body] SaveContractRateRequest request, CancellationToken cancellationToken = default);

	[Delete("/api/clients/contracts/{contractId}/rates/{rateId}")]
	Task DeleteRateAsync(Guid contractId, Guid rateId, CancellationToken cancellationToken = default);
}
