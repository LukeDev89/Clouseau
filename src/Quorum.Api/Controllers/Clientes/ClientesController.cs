using Microsoft.AspNetCore.Authorization;
using Quorum.Contracts.Clientes;
using Quorum.Contracts.Comun;
using Quorum.Services.Clientes;
using Quorum.Services.Comun;

namespace Quorum.Api.Controllers.Clientes;

/// <summary>
/// Módulo Clientes (rutas bajo /api/clientes): read with Clientes.Ver, clients and contacts with Clientes.Editar, contracts and sale rates with
/// Contratos.Editar. The lookups also serve whoever edits projects (Proyectos.Editar).
/// </summary>
[Route("api/clientes")]
[Authorize]
public sealed class ClientesController(IClientService clients, ICurrentUser currentUser) : QuorumControllerBase
{
	[HttpGet]
	[HasPermission(QuorumPermissions.Clientes.Ver)]
	public async Task<ActionResult<PagedResult<ClientListItemDto>>> List([FromQuery] ClientQuery query, CancellationToken cancellationToken) =>
		Ok(await clients.ListAsync(query, cancellationToken));

	[HttpGet("lookup")]
	public async Task<ActionResult<IReadOnlyList<LookupItem>>> Lookup([FromQuery] string? search, CancellationToken cancellationToken)
	{
		EnsureLookup();
		return Ok(await clients.LookupAsync(search, cancellationToken));
	}

	[HttpGet("{id:guid}")]
	[HasPermission(QuorumPermissions.Clientes.Ver)]
	public async Task<ActionResult<ClientDto>> Get(Guid id, CancellationToken cancellationToken) => Ok(await clients.GetAsync(id, cancellationToken));

	[HttpPost]
	[HasPermission(QuorumPermissions.Clientes.Editar)]
	public async Task<ActionResult<ClientDto>> Create([FromBody] SaveClientRequest request, CancellationToken cancellationToken) =>
		Ok(await clients.SaveAsync(null, request, cancellationToken));

	[HttpPut("{id:guid}")]
	[HasPermission(QuorumPermissions.Clientes.Editar)]
	public async Task<ActionResult<ClientDto>> Update(Guid id, [FromBody] SaveClientRequest request, CancellationToken cancellationToken) =>
		Ok(await clients.SaveAsync(id, request, cancellationToken));

	[HttpDelete("{id:guid}")]
	[HasPermission(QuorumPermissions.Clientes.Editar)]
	public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
	{
		await clients.DeleteAsync(id, cancellationToken);
		return NoContent();
	}

	[HttpPost("{id:guid}/contacts")]
	[HasPermission(QuorumPermissions.Clientes.Editar)]
	public async Task<ActionResult<ClientContactDto>> AddContact(Guid id, [FromBody] SaveContactRequest request, CancellationToken cancellationToken) =>
		Ok(await clients.SaveContactAsync(id, null, request, cancellationToken));

	[HttpPut("{id:guid}/contacts/{contactId:guid}")]
	[HasPermission(QuorumPermissions.Clientes.Editar)]
	public async Task<ActionResult<ClientContactDto>> UpdateContact(Guid id, Guid contactId, [FromBody] SaveContactRequest request, CancellationToken cancellationToken) =>
		Ok(await clients.SaveContactAsync(id, contactId, request, cancellationToken));

	[HttpDelete("{id:guid}/contacts/{contactId:guid}")]
	[HasPermission(QuorumPermissions.Clientes.Editar)]
	public async Task<IActionResult> DeleteContact(Guid id, Guid contactId, CancellationToken cancellationToken)
	{
		await clients.DeleteContactAsync(id, contactId, cancellationToken);
		return NoContent();
	}

	[HttpGet("{id:guid}/contracts/lookup")]
	public async Task<ActionResult<IReadOnlyList<LookupItem>>> ContractLookup(Guid id, [FromQuery] bool includeInactive, CancellationToken cancellationToken)
	{
		EnsureLookup();
		return Ok(await clients.ContractLookupAsync(id, includeInactive, cancellationToken));
	}

	[HttpPost("{id:guid}/contracts")]
	[HasPermission(QuorumPermissions.Contratos.Editar)]
	public async Task<ActionResult<ContractDto>> CreateContract(Guid id, [FromBody] SaveContractRequest request, CancellationToken cancellationToken) =>
		Ok(await clients.CreateContractAsync(id, request, cancellationToken));

	[HttpGet("contracts/{contractId:guid}")]
	[HasPermission(QuorumPermissions.Clientes.Ver)]
	public async Task<ActionResult<ContractDto>> GetContract(Guid contractId, CancellationToken cancellationToken) =>
		Ok(await clients.GetContractAsync(contractId, cancellationToken));

	[HttpPut("contracts/{contractId:guid}")]
	[HasPermission(QuorumPermissions.Contratos.Editar)]
	public async Task<ActionResult<ContractDto>> UpdateContract(Guid contractId, [FromBody] SaveContractRequest request, CancellationToken cancellationToken) =>
		Ok(await clients.UpdateContractAsync(contractId, request, cancellationToken));

	[HttpDelete("contracts/{contractId:guid}")]
	[HasPermission(QuorumPermissions.Contratos.Editar)]
	public async Task<IActionResult> DeleteContract(Guid contractId, CancellationToken cancellationToken)
	{
		await clients.DeleteContractAsync(contractId, cancellationToken);
		return NoContent();
	}

	[HttpPost("contracts/{contractId:guid}/rates")]
	[HasPermission(QuorumPermissions.Contratos.Editar)]
	public async Task<ActionResult<ContractRateDto>> AddRate(Guid contractId, [FromBody] SaveContractRateRequest request, CancellationToken cancellationToken) =>
		Ok(await clients.SaveRateAsync(contractId, null, request, cancellationToken));

	[HttpPut("contracts/{contractId:guid}/rates/{rateId:guid}")]
	[HasPermission(QuorumPermissions.Contratos.Editar)]
	public async Task<ActionResult<ContractRateDto>> UpdateRate(Guid contractId, Guid rateId, [FromBody] SaveContractRateRequest request, CancellationToken cancellationToken) =>
		Ok(await clients.SaveRateAsync(contractId, rateId, request, cancellationToken));

	[HttpDelete("contracts/{contractId:guid}/rates/{rateId:guid}")]
	[HasPermission(QuorumPermissions.Contratos.Editar)]
	public async Task<IActionResult> DeleteRate(Guid contractId, Guid rateId, CancellationToken cancellationToken)
	{
		await clients.DeleteRateAsync(contractId, rateId, cancellationToken);
		return NoContent();
	}

	private void EnsureLookup()
	{
		if (!currentUser.IsAdministrator && !currentUser.HasPermission(QuorumPermissions.Clientes.Ver) && !currentUser.HasPermission(QuorumPermissions.Proyectos.Editar))
			throw new ForbiddenException();
	}
}
