using Microsoft.AspNetCore.Authorization;
using Quorum.Contracts.Common;
using Quorum.Contracts.Settings;
using Quorum.Services.Settings;

namespace Quorum.Api.Controllers.Settings;

/// <summary>Configuración > Company. Cualquier user la lee (workday, week work, currencies); editarla requires Settings.Settings.</summary>
[Route("api/system/company")]
public sealed class CompanyController(ICompanyService company) : QuorumControllerBase
{
	[HttpGet]
	[Authorize]
	public async Task<ActionResult<CompanyProfileDto>> Get(CancellationToken cancellationToken) => Ok(await company.GetAsync(cancellationToken));

	[HttpPut]
	[HasPermission(QuorumPermissions.System.Settings)]
	public async Task<ActionResult<CompanyProfileDto>> Update([FromBody] CompanyProfileDto request, CancellationToken cancellationToken) =>
		Ok(await company.UpdateAsync(request, cancellationToken));
}

/// <summary>Configuración > Mail.</summary>
[Route("api/system/mail")]
[HasPermission(QuorumPermissions.System.Settings)]
public sealed class MailController(IMailSettingsService mail) : QuorumControllerBase
{
	[HttpGet]
	public async Task<ActionResult<MailSettingsDto>> Get(CancellationToken cancellationToken) => Ok(await mail.GetAsync(cancellationToken));

	[HttpPut]
	public async Task<ActionResult<MailSettingsDto>> Update([FromBody] MailSettingsDto request, CancellationToken cancellationToken) =>
		Ok(await mail.UpdateAsync(request, cancellationToken));

	[HttpPost("test")]
	public async Task<ActionResult<SendTestMailResponse>> SendTest([FromBody] SendTestMailRequest request, CancellationToken cancellationToken) =>
		Ok(await mail.SendTestAsync(request.To, cancellationToken));

	[HttpGet("queue")]
	public async Task<ActionResult<PagedResult<MailOutboxItemDto>>> Outbox([FromQuery] PageQuery query, CancellationToken cancellationToken) =>
		Ok(await mail.OutboxAsync(query, cancellationToken));
}

/// <summary>Configuración > ExchangeRates. Leerlas: cualquier user (los reports las muestran); cargarlas: Settings.Settings.</summary>
[Route("api/system/exchange-rates")]
public sealed class ExchangeRatesController(ICurrencyRateService rates) : QuorumControllerBase
{
	[HttpGet]
	[Authorize]
	public async Task<ActionResult<PagedResult<CurrencyRateDto>>> List([FromQuery] CurrencyRateQuery query, CancellationToken cancellationToken) =>
		Ok(await rates.ListAsync(query, cancellationToken));

	[HttpPost]
	[HasPermission(QuorumPermissions.System.Settings)]
	public async Task<ActionResult<CurrencyRateDto>> Save([FromBody] SaveCurrencyRateRequest request, CancellationToken cancellationToken) =>
		Ok(await rates.SaveManualAsync(request, cancellationToken));

	[HttpDelete("{id:guid}")]
	[HasPermission(QuorumPermissions.System.Settings)]
	public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
	{
		await rates.DeleteAsync(id, cancellationToken);
		return NoContent();
	}

	[HttpPost("refresh")]
	[HasPermission(QuorumPermissions.System.Settings)]
	public async Task<ActionResult<CurrencyUpdateResult>> UpdateNow(CancellationToken cancellationToken) =>
		Ok(await rates.UpdateFromProviderAsync(cancellationToken));
}

/// <summary>Configuración > Auditoría.</summary>
[Route("api/system/audit")]
[HasPermission(QuorumPermissions.System.Audit)]
public sealed class AuditController(IAuditQueryService audit) : QuorumControllerBase
{
	[HttpGet]
	public async Task<ActionResult<PagedResult<AuditLogDto>>> List([FromQuery] AuditLogQuery query, CancellationToken cancellationToken) =>
		Ok(await audit.ListAsync(query, cancellationToken));
}
