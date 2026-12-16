using Microsoft.AspNetCore.Authorization;
using Quorum.Contracts.Comun;
using Quorum.Contracts.Personas;
using Quorum.Services.Personas;

namespace Quorum.Api.Controllers.Personas;

/// <summary>
/// Módulo Personas (rutas bajo /api/personas): directory and person card (Personas.Ver, visibility in the service), editing (Personas.Editar),
/// costs (Personas.VerCostos / Personas.EditarCostos) and the own profile (any user with a linked person).
/// </summary>
[Route("api/personas")]
[Authorize]
public sealed class PersonasController(IPersonService people) : QuorumControllerBase
{
	[HttpGet]
	[HasPermission(QuorumPermissions.Personas.Ver)]
	public async Task<ActionResult<PagedResult<PersonListItemDto>>> List([FromQuery] PersonQuery query, CancellationToken cancellationToken) =>
		Ok(await people.ListAsync(query, cancellationToken));

	[HttpGet("{id:guid}")]
	[HasPermission(QuorumPermissions.Personas.Ver)]
	public async Task<ActionResult<PersonDto>> Get(Guid id, CancellationToken cancellationToken) => Ok(await people.GetAsync(id, cancellationToken));

	[HttpPost]
	[HasPermission(QuorumPermissions.Personas.Editar)]
	public async Task<ActionResult<PersonDto>> Create([FromBody] SavePersonRequest request, CancellationToken cancellationToken) =>
		Ok(await people.CreateAsync(request, cancellationToken));

	[HttpPut("{id:guid}")]
	[HasPermission(QuorumPermissions.Personas.Editar)]
	public async Task<ActionResult<PersonDto>> Update(Guid id, [FromBody] SavePersonRequest request, CancellationToken cancellationToken) =>
		Ok(await people.UpdateAsync(id, request, cancellationToken));

	[HttpGet("{id:guid}/assignments")]
	[HasPermission(QuorumPermissions.Personas.Ver)]
	public async Task<ActionResult<IReadOnlyList<PersonAssignmentDto>>> Assignments(Guid id, CancellationToken cancellationToken) =>
		Ok(await people.AssignmentsAsync(id, cancellationToken));

	[HttpGet("{id:guid}/cost-rates")]
	[HasPermission(QuorumPermissions.Personas.VerCostos)]
	public async Task<ActionResult<IReadOnlyList<PersonCostRateDto>>> CostRates(Guid id, CancellationToken cancellationToken) =>
		Ok(await people.CostRatesAsync(id, cancellationToken));

	[HttpPost("{id:guid}/cost-rates")]
	[HasPermission(QuorumPermissions.Personas.EditarCostos)]
	public async Task<ActionResult<PersonCostRateDto>> AddCostRate(Guid id, [FromBody] SaveCostRateRequest request, CancellationToken cancellationToken) =>
		Ok(await people.SaveCostRateAsync(id, null, request, cancellationToken));

	[HttpPut("{id:guid}/cost-rates/{rateId:guid}")]
	[HasPermission(QuorumPermissions.Personas.EditarCostos)]
	public async Task<ActionResult<PersonCostRateDto>> UpdateCostRate(Guid id, Guid rateId, [FromBody] SaveCostRateRequest request, CancellationToken cancellationToken) =>
		Ok(await people.SaveCostRateAsync(id, rateId, request, cancellationToken));

	[HttpDelete("{id:guid}/cost-rates/{rateId:guid}")]
	[HasPermission(QuorumPermissions.Personas.EditarCostos)]
	public async Task<IActionResult> DeleteCostRate(Guid id, Guid rateId, CancellationToken cancellationToken)
	{
		await people.DeleteCostRateAsync(id, rateId, cancellationToken);
		return NoContent();
	}

	[HttpPost("{id:guid}/external-accounts")]
	[HasPermission(QuorumPermissions.Personas.Editar)]
	public async Task<ActionResult<ExternalAccountDto>> AddExternalAccount(Guid id, [FromBody] SaveExternalAccountRequest request, CancellationToken cancellationToken) =>
		Ok(await people.SaveExternalAccountAsync(id, null, request, cancellationToken));

	[HttpPut("{id:guid}/external-accounts/{accountId:guid}")]
	[HasPermission(QuorumPermissions.Personas.Editar)]
	public async Task<ActionResult<ExternalAccountDto>> UpdateExternalAccount(Guid id, Guid accountId, [FromBody] SaveExternalAccountRequest request, CancellationToken cancellationToken) =>
		Ok(await people.SaveExternalAccountAsync(id, accountId, request, cancellationToken));

	[HttpDelete("{id:guid}/external-accounts/{accountId:guid}")]
	[HasPermission(QuorumPermissions.Personas.Editar)]
	public async Task<IActionResult> DeleteExternalAccount(Guid id, Guid accountId, CancellationToken cancellationToken)
	{
		await people.DeleteExternalAccountAsync(id, accountId, cancellationToken);
		return NoContent();
	}

	[HttpGet("org-chart")]
	[HasPermission(QuorumPermissions.Personas.Ver)]
	public async Task<ActionResult<IReadOnlyList<OrgChartNodeDto>>> OrgChart(CancellationToken cancellationToken) => Ok(await people.OrgChartAsync(cancellationToken));

	[HttpGet("{id:guid}/avatar")]
	[HasPermission(QuorumPermissions.Personas.Ver)]
	public async Task<ActionResult<AvatarDto>> GetAvatar(Guid id, CancellationToken cancellationToken) => Ok(await people.GetAvatarAsync(id, cancellationToken));

	[HttpPut("{id:guid}/avatar")]
	[HasPermission(QuorumPermissions.Personas.Editar)]
	[RequestSizeLimit(2 * 1024 * 1024)]
	public async Task<IActionResult> SetAvatar(Guid id, [FromBody] AvatarDto request, CancellationToken cancellationToken)
	{
		await people.SetAvatarAsync(id, request, cancellationToken);
		return NoContent();
	}

	[HttpDelete("{id:guid}/avatar")]
	[HasPermission(QuorumPermissions.Personas.Editar)]
	public async Task<IActionResult> DeleteAvatar(Guid id, CancellationToken cancellationToken)
	{
		await people.DeleteAvatarAsync(id, cancellationToken);
		return NoContent();
	}

	[HttpGet("profile")]
	public async Task<ActionResult<ProfileDto>> Profile(CancellationToken cancellationToken) => Ok(await people.ProfileAsync(cancellationToken));

	[HttpPut("profile")]
	public async Task<ActionResult<ProfileDto>> UpdateProfile([FromBody] UpdateProfileRequest request, CancellationToken cancellationToken) =>
		Ok(await people.UpdateProfileAsync(request, cancellationToken));

	[HttpGet("profile/avatar")]
	public async Task<ActionResult<AvatarDto>> GetProfileAvatar(CancellationToken cancellationToken) => Ok(await people.GetProfileAvatarAsync(cancellationToken));

	[HttpPut("profile/avatar")]
	[RequestSizeLimit(2 * 1024 * 1024)]
	public async Task<IActionResult> SetProfileAvatar([FromBody] AvatarDto request, CancellationToken cancellationToken)
	{
		await people.SetProfileAvatarAsync(request, cancellationToken);
		return NoContent();
	}

	[HttpDelete("profile/avatar")]
	public async Task<IActionResult> DeleteProfileAvatar(CancellationToken cancellationToken)
	{
		await people.DeleteProfileAvatarAsync(cancellationToken);
		return NoContent();
	}
}
