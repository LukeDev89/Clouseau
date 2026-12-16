using Bassline.AspNetCore.Devices;
using Bassline.OfflineLicense;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Quorum.Api.Licensing;
using Quorum.Contracts.Errores;
using Quorum.Services.Seguridad;

namespace Quorum.Api.Controllers;

/// <summary>
/// Login propio, refresh y cierre de sesión, cambio y recuperación de contraseña. Licencia delegada: solo inician sesión (y renuevan) los
/// navegadores con asiento en la licencia del servidor; el pedido va firmado por el SDK de la web (AddBasslineDeviceSigning) y Bassline renueva
/// el asiento (no ocupa puestos nuevos: eso es api/License/activate). Con el salto de desarrollo (<see cref="QuorumLicenseBypass"/>) no se pide asiento.
/// </summary>
[Route("api/auth")]
public sealed class AuthController(IAuthService auth, BasslineDeviceGuard seats, QuorumLicenseBypass bypass, ILogger<AuthController> logger) : QuorumControllerBase
{
	[AllowAnonymous]
	[EnableRateLimiting(QuorumRateLimiting.AuthPolicy)]
	[HttpPost("login")]
	public async Task<ActionResult<LoginResponse>> Login([FromBody] LoginRequest request, CancellationToken cancellationToken)
	{
		if (await SeatRejectedAsync(request.MachineId, request.UserName, cancellationToken) is { } rejected)
			return rejected;
		return Ok(await auth.LoginAsync(request, Client(), cancellationToken));
	}

	[AllowAnonymous]
	[EnableRateLimiting(QuorumRateLimiting.AuthPolicy)]
	[HttpPost("refresh")]
	public async Task<ActionResult<LoginResponse>> Refresh([FromBody] RefreshRequest request, CancellationToken cancellationToken)
	{
		if (await SeatRejectedAsync(request.MachineId, null, cancellationToken) is { } rejected)
			return rejected;
		return Ok(await auth.RefreshAsync(request.RefreshToken, Client(), cancellationToken));
	}

	[AllowAnonymous]
	[HttpPost("logout")]
	public async Task<IActionResult> Logout([FromBody] LogoutRequest request, CancellationToken cancellationToken)
	{
		await auth.LogoutAsync(CurrentSessionId, request.RefreshToken, cancellationToken);
		return NoContent();
	}

	[Authorize]
	[HttpGet("me")]
	public async Task<ActionResult<SessionUser>> Me(CancellationToken cancellationToken) =>
		Ok(await auth.GetSessionUserAsync(CurrentUserId, cancellationToken));

	[Authorize]
	[HttpPost("change-password")]
	public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request, CancellationToken cancellationToken)
	{
		await auth.ChangePasswordAsync(CurrentUserId, CurrentSessionId, request, cancellationToken);
		return NoContent();
	}

	[AllowAnonymous]
	[EnableRateLimiting(QuorumRateLimiting.AuthPolicy)]
	[HttpPost("forgot-password")]
	public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request, CancellationToken cancellationToken)
	{
		await auth.ForgotPasswordAsync(request.UserNameOrEmail, Client(), cancellationToken);
		// Siempre 204: no se revela si el usuario existe.
		return NoContent();
	}

	[AllowAnonymous]
	[EnableRateLimiting(QuorumRateLimiting.AuthPolicy)]
	[HttpPost("reset-password")]
	public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request, CancellationToken cancellationToken)
	{
		await auth.ResetPasswordAsync(request, cancellationToken);
		return NoContent();
	}

	[Authorize]
	[HttpGet("sessions")]
	public async Task<ActionResult<IReadOnlyList<SessionDto>>> Sessions(CancellationToken cancellationToken) =>
		Ok(await auth.GetSessionsAsync(CurrentUserId, CurrentSessionId, cancellationToken));

	[Authorize]
	[HttpDelete("sessions/{id:guid}")]
	public async Task<IActionResult> RevokeSession(Guid id, CancellationToken cancellationToken)
	{
		await auth.RevokeSessionAsync(CurrentUserId, id, cancellationToken);
		return NoContent();
	}

	private ClientInfo Client() => new(
		HttpContext.Connection.RemoteIpAddress?.ToString(),
		Request.Headers.UserAgent.ToString(),
		$"{Request.Scheme}://{Request.Host}{Request.PathBase}");

	/// <summary>Null si el puesto tiene asiento (o rige el salto de desarrollo); si no, el rechazo con el texto del SDK.</summary>
	private async Task<ActionResult?> SeatRejectedAsync(string? machineId, string? userName, CancellationToken cancellationToken)
	{
		if (bypass.IsActive)
			return null;
		if (!DeviceIds.IsValid(machineId))
		{
			logger.LogWarning("Login rechazado: el pedido no identifica al puesto");
			return SeatProblem(StatusCodes.Status403Forbidden, ErrorCodes.License.DeviceNotPaired, null);
		}
		var seat = await seats.RenewSeatAsync(HttpContext, machineId!, userName?.Trim(), cancellationToken);
		if (seat.Allowed)
			return null;
		logger.LogWarning("Login rechazado: el asiento del puesto no es válido ({Code})", seat.Code);
		var (status, code) = seat.Code switch
		{
			DelegatedSeats.SeatNotFoundCode => (StatusCodes.Status403Forbidden, ErrorCodes.License.DeviceNotPaired),
			DelegatedSeats.SeatLimitCode => (StatusCodes.Status403Forbidden, ErrorCodes.License.NoSeats),
			DelegatedSeats.UnavailableCode => (StatusCodes.Status503ServiceUnavailable, ErrorCodes.License.SeatAuthorityUnavailable),
			BasslineDeviceProofCodes.KeyMismatch => (StatusCodes.Status403Forbidden, ErrorCodes.License.DeviceKeyMismatch),
			_ => (seat.HttpStatus, ErrorCodes.License.DeviceProofRejected),
		};
		return SeatProblem(status, code, seat);
	}

	private ObjectResult SeatProblem(int status, string code, DeviceGuardResult? seat)
	{
		var problem = ApiProblems.Create(status, code, QuorumServerLicenseErrors.Text(code, null, seat?.SeatsInUse, seat?.MaxSeats));
		// "code" lleva el código del protocolo (lo lee el SDK de la web para reintentar la firma o volver a la pantalla de la clave) y
		// "licenseCode" el de Quorum (lo traduce la web).
		problem.Extensions["licenseCode"] = code;
		if (seat?.Code is { Length: > 0 } protocolCode)
			problem.Extensions["code"] = protocolCode;
		return new ObjectResult(problem) { StatusCode = status };
	}
}
