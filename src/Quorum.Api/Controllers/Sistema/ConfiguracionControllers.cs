using Microsoft.AspNetCore.Authorization;
using Quorum.Contracts.Comun;
using Quorum.Contracts.Sistema;
using Quorum.Services.Sistema;

namespace Quorum.Api.Controllers.Sistema;

/// <summary>Configuración > Empresa. Cualquier usuario la lee (jornada, semana laboral, monedas); editarla pide Sistema.Configuracion.</summary>
[Route("api/sistema/empresa")]
public sealed class EmpresaController(ICompanyService company) : QuorumControllerBase
{
	[HttpGet]
	[Authorize]
	public async Task<ActionResult<CompanyProfileDto>> Get(CancellationToken cancellationToken) => Ok(await company.GetAsync(cancellationToken));

	[HttpPut]
	[HasPermission(QuorumPermissions.Sistema.Configuracion)]
	public async Task<ActionResult<CompanyProfileDto>> Update([FromBody] CompanyProfileDto request, CancellationToken cancellationToken) =>
		Ok(await company.UpdateAsync(request, cancellationToken));
}

/// <summary>Configuración > Correo.</summary>
[Route("api/sistema/correo")]
[HasPermission(QuorumPermissions.Sistema.Configuracion)]
public sealed class CorreoController(IMailSettingsService mail) : QuorumControllerBase
{
	[HttpGet]
	public async Task<ActionResult<MailSettingsDto>> Get(CancellationToken cancellationToken) => Ok(await mail.GetAsync(cancellationToken));

	[HttpPut]
	public async Task<ActionResult<MailSettingsDto>> Update([FromBody] MailSettingsDto request, CancellationToken cancellationToken) =>
		Ok(await mail.UpdateAsync(request, cancellationToken));

	[HttpPost("prueba")]
	public async Task<ActionResult<SendTestMailResponse>> SendTest([FromBody] SendTestMailRequest request, CancellationToken cancellationToken) =>
		Ok(await mail.SendTestAsync(request.To, cancellationToken));

	[HttpGet("cola")]
	public async Task<ActionResult<PagedResult<MailOutboxItemDto>>> Outbox([FromQuery] PageQuery query, CancellationToken cancellationToken) =>
		Ok(await mail.OutboxAsync(query, cancellationToken));
}

/// <summary>Configuración > Cotizaciones. Leerlas: cualquier usuario (los reportes las muestran); cargarlas: Sistema.Configuracion.</summary>
[Route("api/sistema/cotizaciones")]
public sealed class CotizacionesController(ICurrencyRateService rates) : QuorumControllerBase
{
	[HttpGet]
	[Authorize]
	public async Task<ActionResult<PagedResult<CurrencyRateDto>>> List([FromQuery] CurrencyRateQuery query, CancellationToken cancellationToken) =>
		Ok(await rates.ListAsync(query, cancellationToken));

	[HttpPost]
	[HasPermission(QuorumPermissions.Sistema.Configuracion)]
	public async Task<ActionResult<CurrencyRateDto>> Save([FromBody] SaveCurrencyRateRequest request, CancellationToken cancellationToken) =>
		Ok(await rates.SaveManualAsync(request, cancellationToken));

	[HttpDelete("{id:guid}")]
	[HasPermission(QuorumPermissions.Sistema.Configuracion)]
	public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
	{
		await rates.DeleteAsync(id, cancellationToken);
		return NoContent();
	}

	[HttpPost("actualizar")]
	[HasPermission(QuorumPermissions.Sistema.Configuracion)]
	public async Task<ActionResult<CurrencyUpdateResult>> UpdateNow(CancellationToken cancellationToken) =>
		Ok(await rates.UpdateFromProviderAsync(cancellationToken));
}

/// <summary>Configuración > Auditoría.</summary>
[Route("api/sistema/auditoria")]
[HasPermission(QuorumPermissions.Sistema.Auditoria)]
public sealed class AuditoriaController(IAuditQueryService audit) : QuorumControllerBase
{
	[HttpGet]
	public async Task<ActionResult<PagedResult<AuditLogDto>>> List([FromQuery] AuditLogQuery query, CancellationToken cancellationToken) =>
		Ok(await audit.ListAsync(query, cancellationToken));
}
