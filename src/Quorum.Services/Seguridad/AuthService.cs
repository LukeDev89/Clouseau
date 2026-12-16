using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Quorum.Contracts.Errores;
using Quorum.Contracts.Seguridad;
using Quorum.Model.Seguridad;
using Quorum.Services.Sistema;

namespace Quorum.Services.Seguridad;

/// <summary>Datos del pedido que el servicio guarda en la sesión.</summary>
public sealed record ClientInfo(string? IpAddress, string? UserAgent, string? BaseUrl = null);

/// <summary>Login propio, sesiones con refresh token rotativo y revocable, cambio y recuperación de contraseña.</summary>
public interface IAuthService
{
	Task<LoginResponse> LoginAsync(LoginRequest request, ClientInfo client, CancellationToken cancellationToken = default);
	Task<LoginResponse> RefreshAsync(string refreshToken, ClientInfo client, CancellationToken cancellationToken = default);
	Task LogoutAsync(Guid? sessionId, string? refreshToken, CancellationToken cancellationToken = default);
	Task<SessionUser> GetSessionUserAsync(Guid userId, CancellationToken cancellationToken = default);
	Task ChangePasswordAsync(Guid userId, Guid? currentSessionId, ChangePasswordRequest request, CancellationToken cancellationToken = default);
	Task ForgotPasswordAsync(string userNameOrEmail, ClientInfo client, CancellationToken cancellationToken = default);
	Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken cancellationToken = default);
	Task<IReadOnlyList<SessionDto>> GetSessionsAsync(Guid userId, Guid? currentSessionId, CancellationToken cancellationToken = default);
	Task RevokeSessionAsync(Guid userId, Guid sessionId, CancellationToken cancellationToken = default);

	/// <summary>La sesión del JWT sigue vigente (no revocada ni vencida) y el usuario sigue activo.</summary>
	Task<bool> IsSessionActiveAsync(Guid sessionId, CancellationToken cancellationToken = default);
}

public sealed class AuthService(
	QuorumDbContext db,
	IAccessTokenFactory tokens,
	IAuditLogger audit,
	IMailQueue mail,
	TimeProvider clock,
	IOptions<SecurityOptions> options,
	ILogger<AuthService> logger) : IAuthService
{
	private readonly SecurityOptions _options = options.Value;

	public async Task<LoginResponse> LoginAsync(LoginRequest request, ClientInfo client, CancellationToken cancellationToken = default)
	{
		var userName = (request.UserName ?? string.Empty).Trim();
		var now = clock.GetUtcNow();
		var user = await db.Set<User>().FirstOrDefaultAsync(u => u.UserName.ToLower() == userName.ToLower(), cancellationToken);
		if (user is null || !user.IsActive)
		{
			await audit.LogForAsync(user?.Id, userName, AuditActions.LoginFallido, nameof(User), user?.Id.ToString(), new { motivo = user is null ? "inexistente" : "inactivo" }, cancellationToken);
			throw new QuorumException(ErrorCodes.Auth.CredencialesInvalidas, "Usuario o contraseña incorrectos.", 401);
		}

		if (user.LockoutEnd is { } lockedUntil && lockedUntil > now)
		{
			var minutes = (int)Math.Ceiling((lockedUntil - now).TotalMinutes);
			throw new QuorumException(ErrorCodes.Auth.Bloqueado, $"Usuario bloqueado por intentos fallidos. Probá de nuevo en {minutes} minutos.", 401, minutes);
		}

		if (!PasswordHasher.Verify(request.Password, user.PasswordHash))
		{
			user.FailedLoginAttempts++;
			var remaining = _options.MaxFailedAttempts - user.FailedLoginAttempts;
			if (remaining <= 0)
			{
				user.LockoutEnd = now.AddMinutes(_options.LockoutMinutes);
				user.FailedLoginAttempts = 0;
				await db.SaveChangesAsync(cancellationToken);
				await audit.LogForAsync(user.Id, user.UserName, AuditActions.UsuarioBloqueado, nameof(User), user.Id.ToString(), new { minutos = _options.LockoutMinutes }, cancellationToken);
				logger.LogWarning("Usuario {UserName} bloqueado por intentos fallidos", user.UserName);
				throw new QuorumException(ErrorCodes.Auth.Bloqueado, $"Usuario bloqueado por intentos fallidos. Probá de nuevo en {_options.LockoutMinutes} minutos.", 401, _options.LockoutMinutes);
			}
			await db.SaveChangesAsync(cancellationToken);
			await audit.LogForAsync(user.Id, user.UserName, AuditActions.LoginFallido, nameof(User), user.Id.ToString(), new { restantes = remaining }, cancellationToken);
			throw new QuorumException(ErrorCodes.Auth.CredencialesInvalidasConIntentos, $"Usuario o contraseña incorrectos. Te quedan {remaining} intentos.", 401, remaining);
		}

		if (PasswordHasher.NeedsRehash(user.PasswordHash))
			user.PasswordHash = PasswordHasher.Hash(request.Password);
		user.FailedLoginAttempts = 0;
		user.LockoutEnd = null;
		user.LastLoginAt = now;

		var refreshToken = OpaqueTokens.Create();
		var session = new UserSession
		{
			UserId = user.Id,
			RefreshTokenHash = OpaqueTokens.Hash(refreshToken),
			ExpiresAt = request.RememberMe ? now.AddDays(_options.RememberMeDays) : now.AddHours(_options.SessionHours),
			LastUsedAt = now,
			RememberMe = request.RememberMe,
			IpAddress = Truncate(client.IpAddress, 64),
			UserAgent = Truncate(client.UserAgent, 500),
		};
		db.Set<UserSession>().Add(session);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogForAsync(user.Id, user.UserName, AuditActions.LoginOk, nameof(UserSession), session.Id.ToString(), null, cancellationToken);
		return await BuildResponseAsync(user, session, refreshToken, cancellationToken);
	}

	public async Task<LoginResponse> RefreshAsync(string refreshToken, ClientInfo client, CancellationToken cancellationToken = default)
	{
		var now = clock.GetUtcNow();
		var hash = OpaqueTokens.Hash(refreshToken);
		var session = await db.Set<UserSession>().Include(s => s.User).FirstOrDefaultAsync(s => s.RefreshTokenHash == hash, cancellationToken);
		if (session is null)
		{
			// Un refresh token ya rotado que vuelve a aparecer: alguien lo copió. Se cierra esa sesión.
			var reused = await db.Set<UserSession>().Include(s => s.User).FirstOrDefaultAsync(s => s.PreviousRefreshTokenHash == hash, cancellationToken);
			if (reused is not null && reused.RevokedAt is null)
			{
				reused.RevokedAt = now;
				reused.RevokedReason = "reuso";
				await db.SaveChangesAsync(cancellationToken);
				await audit.LogForAsync(reused.UserId, reused.User.UserName, AuditActions.RefreshReutilizado, nameof(UserSession), reused.Id.ToString(), null, cancellationToken);
			}
			throw InvalidSession();
		}

		if (session.RevokedAt is not null || session.ExpiresAt <= now || !session.User.IsActive)
			throw InvalidSession();

		var newToken = OpaqueTokens.Create();
		session.PreviousRefreshTokenHash = session.RefreshTokenHash;
		session.RefreshTokenHash = OpaqueTokens.Hash(newToken);
		session.LastUsedAt = now;
		if (client.IpAddress is not null)
			session.IpAddress = Truncate(client.IpAddress, 64);
		await db.SaveChangesAsync(cancellationToken);
		return await BuildResponseAsync(session.User, session, newToken, cancellationToken);
	}

	public async Task LogoutAsync(Guid? sessionId, string? refreshToken, CancellationToken cancellationToken = default)
	{
		UserSession? session = null;
		if (sessionId is { } id)
			session = await db.Set<UserSession>().FirstOrDefaultAsync(s => s.Id == id, cancellationToken);
		if (session is null && !string.IsNullOrWhiteSpace(refreshToken))
		{
			var hash = OpaqueTokens.Hash(refreshToken);
			session = await db.Set<UserSession>().FirstOrDefaultAsync(s => s.RefreshTokenHash == hash, cancellationToken);
		}
		if (session is null || session.RevokedAt is not null)
			return;
		session.RevokedAt = clock.GetUtcNow();
		session.RevokedReason = "logout";
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogForAsync(session.UserId, null, AuditActions.Logout, nameof(UserSession), session.Id.ToString(), null, cancellationToken);
	}

	public async Task<SessionUser> GetSessionUserAsync(Guid userId, CancellationToken cancellationToken = default)
	{
		var user = await db.Set<User>().AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, cancellationToken) ?? throw new NotFoundException();
		var (roles, permissions) = await RolesAndPermissionsAsync(userId, cancellationToken);
		return ToSessionUser(user, roles, permissions);
	}

	public async Task ChangePasswordAsync(Guid userId, Guid? currentSessionId, ChangePasswordRequest request, CancellationToken cancellationToken = default)
	{
		var user = await db.Set<User>().FirstOrDefaultAsync(u => u.Id == userId, cancellationToken) ?? throw new NotFoundException();
		if (!PasswordHasher.Verify(request.CurrentPassword, user.PasswordHash))
			throw new ValidationRuleException("La contraseña actual no es correcta.", ErrorCodes.Auth.ContrasenaActualIncorrecta);
		PasswordPolicy.Ensure(request.NewPassword, _options.PasswordMinLength);
		if (request.NewPassword == request.CurrentPassword)
			throw new ValidationRuleException("La contraseña nueva tiene que ser distinta de la actual.", ErrorCodes.Auth.ContrasenaDebil, _options.PasswordMinLength);

		user.PasswordHash = PasswordHasher.Hash(request.NewPassword);
		user.MustChangePassword = false;
		await RevokeAllAsync(userId, "cambio de contraseña", except: currentSessionId, cancellationToken);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogForAsync(user.Id, user.UserName, AuditActions.ContrasenaCambiada, nameof(User), user.Id.ToString(), null, cancellationToken);
	}

	public async Task ForgotPasswordAsync(string userNameOrEmail, ClientInfo client, CancellationToken cancellationToken = default)
	{
		var key = (userNameOrEmail ?? string.Empty).Trim().ToLower();
		if (key.Length == 0)
			return;
		var user = await db.Set<User>().FirstOrDefaultAsync(u => u.IsActive && (u.UserName.ToLower() == key || (u.Email != null && u.Email.ToLower() == key)), cancellationToken);
		// Siempre la misma respuesta: no se revela si el usuario existe.
		if (user is null || string.IsNullOrWhiteSpace(user.Email))
		{
			logger.LogInformation("Recuperación pedida para un usuario inexistente o sin correo");
			return;
		}

		var token = OpaqueTokens.Create();
		var expires = clock.GetUtcNow().AddMinutes(_options.PasswordResetMinutes);
		db.Set<PasswordResetToken>().Add(new PasswordResetToken { UserId = user.Id, TokenHash = OpaqueTokens.Hash(token), ExpiresAt = expires });
		await db.SaveChangesAsync(cancellationToken);

		var baseUrl = (string.IsNullOrWhiteSpace(_options.PublicBaseUrl) ? client.BaseUrl : _options.PublicBaseUrl)?.TrimEnd('/') ?? string.Empty;
		var link = $"{baseUrl}/restablecer-contrasena?token={Uri.EscapeDataString(token)}";
		await mail.EnqueueAsync(user.Email, "Quorum: restablecer contraseña",
			MailTemplates.PasswordReset(user.DisplayName, link, _options.PasswordResetMinutes), "auth.recuperacion", cancellationToken: cancellationToken);
		await audit.LogForAsync(user.Id, user.UserName, AuditActions.RecuperacionPedida, nameof(User), user.Id.ToString(), null, cancellationToken);
	}

	public async Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken cancellationToken = default)
	{
		var now = clock.GetUtcNow();
		var hash = OpaqueTokens.Hash(request.Token);
		var reset = await db.Set<PasswordResetToken>().Include(t => t.User).FirstOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);
		if (reset is null || reset.UsedAt is not null || reset.ExpiresAt <= now || !reset.User.IsActive)
			throw new ValidationRuleException("El enlace para restablecer la contraseña no es válido o venció.", ErrorCodes.Auth.TokenRecuperacionInvalido);
		PasswordPolicy.Ensure(request.NewPassword, _options.PasswordMinLength);

		reset.UsedAt = now;
		reset.User.PasswordHash = PasswordHasher.Hash(request.NewPassword);
		reset.User.MustChangePassword = false;
		reset.User.LockoutEnd = null;
		reset.User.FailedLoginAttempts = 0;
		await RevokeAllAsync(reset.UserId, "restablecimiento de contraseña", except: null, cancellationToken);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogForAsync(reset.UserId, reset.User.UserName, AuditActions.ContrasenaRestablecida, nameof(User), reset.UserId.ToString(), null, cancellationToken);
	}

	public async Task<IReadOnlyList<SessionDto>> GetSessionsAsync(Guid userId, Guid? currentSessionId, CancellationToken cancellationToken = default)
	{
		var now = clock.GetUtcNow();
		var sessions = await db.Set<UserSession>().AsNoTracking()
			.Where(s => s.UserId == userId && s.RevokedAt == null && s.ExpiresAt > now)
			.OrderByDescending(s => s.LastUsedAt)
			.ToListAsync(cancellationToken);
		return sessions.Select(s => new SessionDto(s.Id, s.CreatedAt, s.LastUsedAt, s.ExpiresAt, s.UserAgent, s.IpAddress, s.Id == currentSessionId)).ToList();
	}

	public async Task RevokeSessionAsync(Guid userId, Guid sessionId, CancellationToken cancellationToken = default)
	{
		var session = await db.Set<UserSession>().FirstOrDefaultAsync(s => s.Id == sessionId && s.UserId == userId, cancellationToken) ?? throw new NotFoundException();
		if (session.RevokedAt is not null)
			return;
		session.RevokedAt = clock.GetUtcNow();
		session.RevokedReason = "cerrada por el usuario";
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(AuditActions.SesionRevocada, nameof(UserSession), session.Id.ToString(), null, cancellationToken);
	}

	public async Task<bool> IsSessionActiveAsync(Guid sessionId, CancellationToken cancellationToken = default)
	{
		var now = clock.GetUtcNow();
		return await db.Set<UserSession>().AsNoTracking()
			.AnyAsync(s => s.Id == sessionId && s.RevokedAt == null && s.ExpiresAt > now && s.User.IsActive, cancellationToken);
	}

	/// <summary>Revoca todas las sesiones abiertas del usuario (sin guardar).</summary>
	internal async Task RevokeAllAsync(Guid userId, string reason, Guid? except, CancellationToken cancellationToken)
	{
		var now = clock.GetUtcNow();
		var open = await db.Set<UserSession>().Where(s => s.UserId == userId && s.RevokedAt == null && s.Id != except).ToListAsync(cancellationToken);
		foreach (var s in open)
		{
			s.RevokedAt = now;
			s.RevokedReason = reason;
		}
	}

	private async Task<LoginResponse> BuildResponseAsync(User user, UserSession session, string refreshToken, CancellationToken cancellationToken)
	{
		var (roles, permissions) = await RolesAndPermissionsAsync(user.Id, cancellationToken);
		var (jwt, expires) = tokens.Create(user, session.Id, roles, permissions);
		return new LoginResponse(jwt, refreshToken, expires, ToSessionUser(user, roles, permissions));
	}

	private async Task<(IReadOnlyList<string> Roles, IReadOnlyList<string> Permissions)> RolesAndPermissionsAsync(Guid userId, CancellationToken cancellationToken)
	{
		var roles = await db.Set<UserRole>().AsNoTracking().Where(ur => ur.UserId == userId).Select(ur => ur.Role.Name).OrderBy(n => n).ToListAsync(cancellationToken);
		var permissions = await db.Set<RolePermission>().AsNoTracking()
			.Where(rp => rp.Role.UserRoles.Any(ur => ur.UserId == userId))
			.Select(rp => rp.Permission).Distinct().ToListAsync(cancellationToken);
		// Solo permisos que existen (un permiso viejo en la base no viaja).
		return (roles, permissions.Where(QuorumPermissions.Exists).OrderBy(p => p, StringComparer.Ordinal).ToList());
	}

	private static SessionUser ToSessionUser(User user, IReadOnlyList<string> roles, IReadOnlyList<string> permissions) =>
		new(user.Id, user.UserName, user.DisplayName, user.Email, user.PersonId, roles, permissions, user.MustChangePassword);

	private static QuorumException InvalidSession() =>
		new(ErrorCodes.Auth.SesionInvalida, "La sesión venció o fue cerrada. Volvé a iniciar sesión.", 401);

	private static string? Truncate(string? value, int max) => value is null || value.Length <= max ? value : value[..max];
}
