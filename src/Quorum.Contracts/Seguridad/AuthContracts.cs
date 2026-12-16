using Quorum.Contracts.Comun;
using Refit;

namespace Quorum.Contracts.Seguridad;

public sealed class LoginRequest
{
	public string UserName { get; set; } = string.Empty;
	public string Password { get; set; } = string.Empty;
	public bool RememberMe { get; set; }

	/// <summary>Identificador del puesto (navegador vinculado, BasslineAuthConfig.MachineIdOverride). El SDK firma el pedido con la clave del navegador.</summary>
	public string? MachineId { get; set; }
}

/// <summary>Usuario de la sesión (lo que la web necesita para el menú y los permisos).</summary>
public sealed record SessionUser(
	Guid Id,
	string UserName,
	string DisplayName,
	string? Email,
	Guid? PersonId,
	IReadOnlyList<string> Roles,
	IReadOnlyList<string> Permissions,
	bool MustChangePassword);

public sealed record LoginResponse(string AccessToken, string RefreshToken, DateTimeOffset AccessTokenExpiresAt, SessionUser User);

public sealed class RefreshRequest
{
	public string RefreshToken { get; set; } = string.Empty;

	/// <summary>Puesto (navegador) que renueva su asiento; el pedido va firmado por el SDK (AddBasslineDeviceSigning).</summary>
	public string? MachineId { get; set; }
}

public sealed class LogoutRequest
{
	public string? RefreshToken { get; set; }
}

public sealed class ChangePasswordRequest
{
	public string CurrentPassword { get; set; } = string.Empty;
	public string NewPassword { get; set; } = string.Empty;
}

public sealed class ForgotPasswordRequest
{
	/// <summary>Usuario o correo.</summary>
	public string UserNameOrEmail { get; set; } = string.Empty;
}

public sealed class ResetPasswordRequest
{
	public string Token { get; set; } = string.Empty;
	public string NewPassword { get; set; } = string.Empty;
}

/// <summary>Sesión abierta del usuario (para "cerrar las otras sesiones").</summary>
public sealed record SessionDto(Guid Id, DateTimeOffset CreatedAt, DateTimeOffset LastUsedAt, DateTimeOffset ExpiresAt, string? UserAgent, string? IpAddress, bool IsCurrent);

/// <summary>Autenticación propia de Quorum (api/auth).</summary>
[QuorumApi]
public interface IAuthApi
{
	[Post("/api/auth/login")]
	Task<LoginResponse> LoginAsync([Body] LoginRequest request, CancellationToken cancellationToken = default);

	[Post("/api/auth/refresh")]
	Task<LoginResponse> RefreshAsync([Body] RefreshRequest request, CancellationToken cancellationToken = default);

	[Post("/api/auth/logout")]
	Task LogoutAsync([Body] LogoutRequest request, CancellationToken cancellationToken = default);

	[Get("/api/auth/me")]
	Task<SessionUser> MeAsync(CancellationToken cancellationToken = default);

	[Post("/api/auth/change-password")]
	Task ChangePasswordAsync([Body] ChangePasswordRequest request, CancellationToken cancellationToken = default);

	[Post("/api/auth/forgot-password")]
	Task ForgotPasswordAsync([Body] ForgotPasswordRequest request, CancellationToken cancellationToken = default);

	[Post("/api/auth/reset-password")]
	Task ResetPasswordAsync([Body] ResetPasswordRequest request, CancellationToken cancellationToken = default);

	[Get("/api/auth/sessions")]
	Task<IReadOnlyList<SessionDto>> SessionsAsync(CancellationToken cancellationToken = default);

	[Delete("/api/auth/sessions/{id}")]
	Task RevokeSessionAsync(Guid id, CancellationToken cancellationToken = default);
}
