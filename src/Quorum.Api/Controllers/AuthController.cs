using Bassline.AspNetCore.Licensing;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Quorum.Contracts.Errors;
using Quorum.Services.Security;

namespace Quorum.Api.Controllers;

/// <summary>
/// Own login, refresh and logout, password change and recovery. Delegated license: only browsers with a seat in the server license
/// can sign in (and refresh); the request is signed by the web SDK (AddBasslineDeviceSigning) and Bassline renews the seat
/// (it does not take new seats: that is the SDK's api/License/activate). The rejection is the SDK's standard response.
/// </summary>
[Route("api/auth")]
public sealed class AuthController(IAuthService auth) : QuorumControllerBase
{
	[AllowAnonymous]
	[EnableRateLimiting(QuorumRateLimiting.AuthPolicy)]
	[HttpPost("login")]
	[BasslineSeat]
	public async Task<ActionResult<LoginResponse>> Login([FromBody] LoginRequest request, CancellationToken cancellationToken) =>
		Ok(await auth.LoginAsync(request, Client(), cancellationToken));

	[AllowAnonymous]
	[EnableRateLimiting(QuorumRateLimiting.AuthPolicy)]
	[HttpPost("refresh")]
	[BasslineSeat]
	public async Task<ActionResult<LoginResponse>> Refresh([FromBody] RefreshRequest request, CancellationToken cancellationToken) =>
		Ok(await auth.RefreshAsync(request.RefreshToken, Client(), cancellationToken));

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
		// Always 204: does not reveal whether the user exists.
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
}
