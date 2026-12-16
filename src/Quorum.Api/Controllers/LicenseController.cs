using System.Net;
using Bassline.AspNetCore.Devices;
using Bassline.AspNetCore.Licensing;
using Bassline.AuthSDK.Models;
using Bassline.OfflineLicense;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Quorum.Api.Licensing;
using Quorum.Contracts.Errores;
using Quorum.Contracts.Licencia;

namespace Quorum.Api.Controllers;

/// <summary>
/// Licencia delegada (contrato de Bassline.AuthSDK DelegatedClient, igual que Tecton): el navegador pide <c>device-session</c> y se vincula con
/// <c>activate</c> (la clave de la licencia del servidor). La API es la única que habla con Bassline. Cada navegador vinculado ocupa un puesto;
/// los asientos viven solo en Bassline. La primera activación de la licencia del servidor, solo desde el propio servidor (loopback) o por un
/// usuario con Sistema.Configuracion. Con el salto de desarrollo (<see cref="QuorumLicenseBypass"/>) todo pasa sin Bassline.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public sealed class LicenseController : ControllerBase
{
	private readonly BasslineServerLicenseWorker _license;
	private readonly IServerLicenseState _state;
	private readonly ServerLicenseProvisioner _provisioner;
	private readonly IOptionsMonitor<BasslineServerLicenseOptions> _serverOptions;
	private readonly BasslineDesktopActivation _desktops;
	private readonly BasslineDeviceGuard _deviceGuard;
	private readonly ILogger<LicenseController> _logger;
	private readonly QuorumLicenseBypass _bypass;

	public LicenseController(
		BasslineServerLicenseWorker license,
		IServerLicenseState state,
		ServerLicenseProvisioner provisioner,
		IOptionsMonitor<BasslineServerLicenseOptions> serverOptions,
		BasslineDesktopActivation desktops,
		BasslineDeviceGuard deviceGuard,
		ILogger<LicenseController> logger,
		QuorumLicenseBypass bypass)
	{
		_bypass = bypass;
		_license = license;
		_state = state;
		_provisioner = provisioner;
		_serverOptions = serverOptions;
		_desktops = desktops;
		_deviceGuard = deviceGuard;
		_logger = logger;
	}

	private bool RequiresAdminToActivate => _provisioner.RequiresAdminToActivate(_serverOptions.CurrentValue);

	public sealed class DeviceSessionRequest
	{
		public string? MachineId { get; set; }
	}

	public sealed class ActivateRequest
	{
		public string? ActivationKey { get; set; }
		public string? MachineId { get; set; }
	}

	/// <summary>Sesión de un equipo ya vinculado: renueva su asiento en Bassline (no ocupa puestos nuevos: eso es <see cref="Activate"/>).</summary>
	[AllowAnonymous]
	[HttpPost("device-session")]
	public async Task<IActionResult> DeviceSession([FromBody] DeviceSessionRequest request)
	{
		if (!DeviceIds.IsValid(request.MachineId))
			return Error(HttpStatusCode.BadRequest, ErrorCodes.License.InvalidDevice);
		if (_bypass.IsActive)
			return Ok(new { success = true, licenseId = "desarrollo", licenseExpiration = (DateTime?)null, maxUsers = 0 });
		if (QuorumServerLicenseErrors.Reason(_state) is { } reason)
			return Error(HttpStatusCode.ServiceUnavailable, reason, QuorumServerLicenseErrors.Text(reason, _state));
		// §26.8: Bassline renueva el asiento solo con la firma de la instalación dueña; un equipo sin asiento se activa con la clave.
		var seat = await _deviceGuard.RenewSeatAsync(HttpContext, request.MachineId!, cancellationToken: HttpContext.RequestAborted);
		if (!seat.Allowed)
			return SeatError(seat);

		return Ok(new { success = true, licenseId = _state.LicenseId, licenseExpiration = _state.ExpirationDate, maxUsers = _state.MaxUsers });
	}

	/// <summary>Vincula el equipo con la clave de la licencia del servidor: lo único que toma un asiento (ver la clase).</summary>
	[AllowAnonymous]
	[HttpPost("activate")]
	public async Task<IActionResult> Activate([FromBody] ActivateRequest request, CancellationToken cancellationToken)
	{
		var key = request.ActivationKey?.Trim() ?? string.Empty;
		if (BasslineDesktopActivation.NormalizeKey(key).Length == 0)
			return Error(HttpStatusCode.BadRequest, ErrorCodes.License.InvalidKey);
		if (!DeviceIds.IsValid(request.MachineId))
			return Error(HttpStatusCode.BadRequest, ErrorCodes.License.InvalidDevice);
		var device = request.MachineId!;
		if (_bypass.IsActive)
			return Ok(new { success = true, licenseKind = "Primary" });

		// Todo lo de la licencia lo resuelve el SDK (1.19.1): firma obligatoria, reconocer la clave del servidor sin gastar activaciones en
		// Bassline, identificar cualquier otra clave y tomar el asiento. Quorum solo traduce el resultado a sus códigos de error.
		var result = await _desktops.ActivateAsync(HttpContext, key, device, cancellationToken: cancellationToken);
		switch (result.Outcome)
		{
			case DesktopActivationOutcome.SeatTaken:
				return Ok(new { success = true, licenseKind = "Primary" });
			case DesktopActivationOutcome.SeatRejected:
				return SeatError(result.Seat!);
			case DesktopActivationOutcome.ProofRequired:
				return DeviceProofError(StatusCodes.Status401Unauthorized, BasslineDeviceProofCodes.Required);
			case DesktopActivationOutcome.InvalidKey:
				return Error(HttpStatusCode.BadRequest, ErrorCodes.License.InvalidKey);
			case DesktopActivationOutcome.Unavailable:
				// Sin Bassline no se activan equipos nuevos (§26.8.4).
				return SeatCodeError(StatusCodes.Status503ServiceUnavailable, new DeviceGuardResult { Code = DelegatedSeats.UnavailableCode }, ErrorCodes.License.SeatAuthorityUnavailable);
			case DesktopActivationOutcome.KeyRejected:
				// El motivo ya viene del SDK en el idioma del pedido.
				return Error(HttpStatusCode.BadRequest, ErrorCodes.License.InvalidKey, result.Error);
			case DesktopActivationOutcome.OtherLicense:
				return SeatCodeError(StatusCodes.Status403Forbidden, new DeviceGuardResult { Code = DelegatedSeats.LicenseMismatchCode }, ErrorCodes.License.OtherLicense);
			case DesktopActivationOutcome.Annex:
				// Quorum no tiene licencias anexas: el equipo no queda vinculado.
				_logger.LogWarning("Clave en modo anexa rechazada para el equipo {Device}: Quorum no tiene licencias anexas", device);
				return Error(HttpStatusCode.BadRequest, ErrorCodes.License.AnnexNotSupported);
		}

		// El servidor no tiene licencia válida (ServerNotReady): activarlo solo desde el propio servidor o con un administrador (con clave
		// aprovisionada, solo un administrador).
		if (ManageServerLicenseDenied() is { } denied)
			return RequiresAdminToActivate || _state.Failure == ServerLicenseFailure.NotActivated
				? denied
				: Error(HttpStatusCode.Forbidden, QuorumServerLicenseErrors.Reason(_state)!, QuorumServerLicenseErrors.Text(QuorumServerLicenseErrors.Reason(_state)!, _state));

		var activation = await _license.ActivateAsync(key, cancellationToken);
		if (!activation.Success)
			return ActivationError(activation);
		_logger.LogInformation("Licencia del servidor activada desde {Remote}", HttpContext.Connection.RemoteIpAddress);
		return await ActivateSeatAsync(device, _state.LicenseId!, cancellationToken);
	}

	/// <summary>Activa o reemplaza la licencia del servidor sin vincular equipos (desde el servidor o un administrador).</summary>
	[AllowAnonymous]
	[HttpPost("server/activate")]
	public async Task<IActionResult> ActivateServer([FromBody] ServerActivationRequest request, CancellationToken cancellationToken)
	{
		if (ManageServerLicenseDenied() is { } denied)
			return denied;
		if (BasslineDesktopActivation.NormalizeKey(request.ActivationKey ?? "").Length == 0)
			return Error(HttpStatusCode.BadRequest, ErrorCodes.License.InvalidKey);
		var activation = await _license.ActivateAsync(request.ActivationKey!, cancellationToken);
		return activation.Success ? Ok(new { success = true }) : ActivationError(activation);
	}

	/// <summary>
	/// Rechazo de la activación de la licencia del servidor (lo decide el SDK, con vuelta al archivo anterior): Bassline caído 502
	/// <see cref="ErrorCodes.License.BasslineUnreachable"/>; clave rechazada por Bassline 400 con su mensaje; clave anexa 400
	/// <see cref="ErrorCodes.License.AnnexNotSupported"/> (Quorum no tiene anexas); licencia nueva que no valida 400 con el motivo.
	/// </summary>
	private ObjectResult ActivationError(ServerLicenseActivationOutcome activation)
	{
		var code = QuorumServerLicenseErrors.Code(activation.Failure) ?? ErrorCodes.License.ServerInvalid;
		// Clave rechazada por Bassline: el motivo de la activación del SDK (ya en el idioma del pedido).
		var text = activation.Failure == ServerLicenseFailure.InvalidKey && activation.Activation is { Success: false, Error: { Length: > 0 } rejected }
			? rejected
			: QuorumServerLicenseErrors.Text(code, _state);
		return Error((HttpStatusCode)activation.StatusCode, code, text);
	}

	// Sin listado ni liberación de puestos en Quorum (PROTOCOL §26.8): el asiento de otra PC se libera en Bassline (Mi cuenta del titular,
	// panel del creador o ControlPanel); desde el equipo, «Desactivar en esta PC» (POST api/bassline/license/release, firmado por la PC dueña).

	/// <summary>
	/// Toma el asiento del equipo en Bassline con la firma del pedido y la licencia de la clave ingresada (§26.8.1). Sin etiqueta del asiento:
	/// Quorum no manda datos personales (nombre del equipo o del usuario de Windows) a Bassline.
	/// </summary>
	private async Task<IActionResult> ActivateSeatAsync(string device, string licenseId, CancellationToken cancellationToken)
	{
		var seat = await _deviceGuard.ActivateSeatAsync(HttpContext, device, licenseId, cancellationToken: cancellationToken);
		if (!seat.Allowed)
			return SeatError(seat);
		if (seat.Status == "claimed")
			_logger.LogInformation("Equipo {Device} vinculado a la licencia del servidor ({Used}/{Max} puestos)", device, seat.SeatsInUse, seat.MaxSeats);
		return Ok(new { success = true, licenseKind = "Primary" });
	}

	/// <summary>
	/// Null si el pedido puede activar o reemplazar la licencia del servidor: un administrador con sesión o, sin clave aprovisionada, el
	/// propio servidor (loopback). Con clave aprovisionada (§25) el loopback no alcanza: sin sesión 401 y sin rol de administrador 403.
	/// </summary>
	private ObjectResult? ManageServerLicenseDenied()
	{
		var authenticated = User.Identity?.IsAuthenticated == true;
		if (authenticated && User.HasClaim(QuorumPermissions.ClaimType, QuorumPermissions.Sistema.Configuracion))
			return null;
		if (RequiresAdminToActivate)
			return Error(authenticated ? HttpStatusCode.Forbidden : HttpStatusCode.Unauthorized, ErrorCodes.License.ServerProvisioned);

		var remote = HttpContext.Connection.RemoteIpAddress;
		if (remote is { IsIPv4MappedToIPv6: true })
			remote = remote.MapToIPv4();
		if (remote is not null && IPAddress.IsLoopback(remote))
			return null;
		return Error(HttpStatusCode.Forbidden, ErrorCodes.License.ActivateFromServer);
	}

	/// <summary>
	/// Rechazo del asiento (§26.8.2), siempre con el <c>code</c> del protocolo y los números de asientos: sin puestos libres 403
	/// <see cref="ErrorCodes.License.NoSeats"/>; sin asiento 403 <see cref="ErrorCodes.License.DeviceNotPaired"/> (el escritorio va a la
	/// pantalla de la clave); clave de otra licencia 403 <see cref="ErrorCodes.License.OtherLicense"/>; Bassline no disponible y equipo sin
	/// asiento confirmado 503 <see cref="ErrorCodes.License.SeatAuthorityUnavailable"/>; lo demás es un rechazo de la firma.
	/// </summary>
	private ObjectResult SeatError(DeviceGuardResult seat)
	{
		if (seat.SeatLimit)
			return SeatCodeError(StatusCodes.Status403Forbidden, seat, ErrorCodes.License.NoSeats);
		if (seat.Code == DelegatedSeats.SeatNotFoundCode)
			return SeatCodeError(StatusCodes.Status403Forbidden, seat, ErrorCodes.License.DeviceNotPaired);
		if (seat.Code == DelegatedSeats.LicenseMismatchCode)
			return SeatCodeError(StatusCodes.Status403Forbidden, seat, ErrorCodes.License.OtherLicense);
		if (seat.Code == DelegatedSeats.UnavailableCode)
			return SeatCodeError(StatusCodes.Status503ServiceUnavailable, seat, ErrorCodes.License.SeatAuthorityUnavailable);
		return DeviceProofError(seat.HttpStatus, seat.Code);
	}

	private ObjectResult SeatCodeError(int status, DeviceGuardResult seat, string error)
	{
		_logger.LogWarning("Asiento rechazado en {Path}: {Code}", HttpContext.Request.Path.Value, seat.Code);
		return StatusCode(status, new
		{
			success = false, code = seat.Code, error = QuorumServerLicenseErrors.Text(error, null, seat.SeatsInUse, seat.MaxSeats), licenseCode = error,
			seatsInUse = seat.SeatsInUse, maxSeats = seat.MaxSeats
		});
	}

	/// <summary>
	/// Rechazo de la firma de dispositivo: <c>code</c> es el del protocolo (§26.6, lo lee el cliente delegado del SDK) y <c>error</c> el código
	/// de Quorum que el escritorio muestra en su idioma.
	/// </summary>

	private ObjectResult DeviceProofError(int status, string? code)
	{
		var error = code == BasslineDeviceProofCodes.KeyMismatch ? ErrorCodes.License.DeviceKeyMismatch : ErrorCodes.License.DeviceProofRejected;
		_logger.LogWarning("Firma de dispositivo rechazada en {Path}: {Code}", HttpContext.Request.Path.Value, code);
		return StatusCode(status, new { success = false, code, error = QuorumServerLicenseErrors.Text(error), licenseCode = error });
	}

	/// <summary>Rechazo: <c>error</c> es el texto del SDK en el idioma del pedido y <c>licenseCode</c> el código de Quorum.</summary>
	private ObjectResult Error(HttpStatusCode status, string licenseCode, string? text = null) =>
		StatusCode((int)status, new { success = false, error = text ?? QuorumServerLicenseErrors.Text(licenseCode), licenseCode });
}
