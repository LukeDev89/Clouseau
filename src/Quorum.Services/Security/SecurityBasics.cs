using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using Quorum.Contracts.Errors;
using Quorum.Model.Security;

namespace Quorum.Services.Security;

/// <summary>Opciones de security (sección <c>Security</c> de appsettings).</summary>
public sealed class SecurityOptions
{
	public const string SectionName = "Security";

	/// <summary>Attempts fallidos consecutive before de lock el user.</summary>
	public int MaxFailedAttempts { get; set; } = 5;
	public int LockoutMinutes { get; set; } = 15;

	/// <summary>Vida del JWT. Corta: la sesión sigue with el refresh token.</summary>
	public int AccessTokenMinutes { get; set; } = 15;

	/// <summary>Duración de una sesión sin "RememberMe".</summary>
	public int SessionHours { get; set; } = 12;

	/// <summary>Duración de una sesión with "RememberMe".</summary>
	public int RememberMeDays { get; set; } = 30;

	public int PasswordResetMinutes { get; set; } = 60;
	public int PasswordMinLength { get; set; } = 8;

	/// <summary>URL pública de la web (para los enlaces de los correos). Vacía = la del request.</summary>
	public string? PublicBaseUrl { get; set; }
}

/// <summary>Hash de contraseñas with BCrypt (sal propia por user).</summary>
public static class PasswordHasher
{
	public const int WorkFactor = 11;

	public static string Hash(string password) => BCrypt.Net.BCrypt.HashPassword(password ?? string.Empty, WorkFactor);

	public static bool Verify(string password, string? storedHash)
	{
		if (string.IsNullOrEmpty(storedHash))
			return false;
		try
		{
			return BCrypt.Net.BCrypt.Verify(password ?? string.Empty, storedHash);
		}
		catch (BCrypt.Net.SaltParseException)
		{
			return false;
		}
	}

	public static bool NeedsRehash(string storedHash)
	{
		try
		{
			return BCrypt.Net.BCrypt.PasswordNeedsRehash(storedHash, WorkFactor);
		}
		catch (BCrypt.Net.SaltParseException)
		{
			return true;
		}
	}
}

/// <summary>Política de contraseñas: largo mínimo, al less una letra y un número.</summary>
public static class PasswordPolicy
{
	public static bool IsValid(string? password, int minLength) =>
		password is not null && password.Length >= minLength && password.Any(char.IsLetter) && password.Any(char.IsDigit);

	public static void Ensure(string? password, int minLength)
	{
		if (!IsValid(password, minLength))
			throw new ValidationRuleException($"La contraseña debe tener al menos {minLength} caracteres, con letras y números.", ErrorCodes.Auth.WeakPassword, minLength);
	}

	/// <summary>Contraseña aleatoria que cumple la política (para altas y blanqueos sin contraseña indicada).</summary>
	public static string Generate(int length = 14)
	{
		const string letters = "abcdefghijkmnopqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ";
		const string digits = "23456789";
		const string all = letters + digits;
		var chars = new char[Math.Max(length, 8)];
		for (var i = 0; i < chars.Length; i++)
			chars[i] = all[RandomNumberGenerator.GetInt32(all.Length)];
		chars[0] = letters[RandomNumberGenerator.GetInt32(letters.Length)];
		chars[^1] = digits[RandomNumberGenerator.GetInt32(digits.Length)];
		return new string(chars);
	}
}

/// <summary>Tokens opacos (refresh y recuperación): se entregan una sola vez y se guarda su SHA-256.</summary>
public static class OpaqueTokens
{
	public static string Create() => WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

	public static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token ?? string.Empty)));
}

/// <summary>Arma el JWT de access. Lo implementa la API (firma with la key autogenerada).</summary>
public interface IAccessTokenFactory
{
	/// <summary>Devuelve el JWT y su vencimiento.</summary>
	(string Token, DateTimeOffset ExpiresAt) Create(User user, Guid sessionId, IReadOnlyCollection<string> roles, IReadOnlyCollection<string> permissions);
}

/// <summary>Actions auditadas del núcleo. Each módulo define las suyas with su prefijo ("hours.weekApproved").</summary>
public static class AuditActions
{
	public const string LoginOk = "auth.login";
	public const string LoginFailed = "auth.loginFailed";
	public const string UserLocked = "auth.userLocked";
	public const string Logout = "auth.logout";
	public const string RefreshReused = "auth.refreshReused";
	public const string PasswordChanged = "auth.passwordChanged";
	public const string RecoveryRequested = "auth.recoveryRequested";
	public const string PasswordRestored = "auth.passwordRestored";
	public const string SessionRevoked = "auth.sessionRevoked";
	public const string UserCreated = "users.created";
	public const string UserUpdated = "users.updated";
	public const string UserUnlocked = "users.unlocked";
	public const string PasswordReset = "users.passwordReset";
	public const string SessionsRevoked = "users.sessionsRevoked";
	public const string RoleCreated = "roles.created";
	public const string RoleUpdated = "roles.updated";
	public const string RoleDeleted = "roles.deleted";
	public const string CompanyUpdated = "system.companyUpdated";
	public const string MailUpdated = "system.mailUpdated";
	public const string ExchangeRateLoaded = "system.exchangeRateLoaded";
	public const string ExchangeRateDeleted = "system.exchangeRateDeleted";
}

/// <summary>Registro de actions sensibles en <see cref="AuditLog"/>.</summary>
public interface IAuditLogger
{
	/// <summary>Agrega el registro y guarda (no depende de other SaveChanges).</summary>
	Task LogAsync(string action, string? entityType = null, string? entityId = null, object? data = null, CancellationToken cancellationToken = default);

	/// <summary>Igual, with user explícito (login failed, workers).</summary>
	Task LogForAsync(Guid? userId, string? userName, string action, string? entityType = null, string? entityId = null, object? data = null, CancellationToken cancellationToken = default);
}

public sealed class AuditLogger(QuorumDbContext db, ICurrentUser currentUser, TimeProvider clock) : IAuditLogger
{
	private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

	public Task LogAsync(string action, string? entityType = null, string? entityId = null, object? data = null, CancellationToken cancellationToken = default) =>
		LogForAsync(currentUser.UserId, currentUser.UserName, action, entityType, entityId, data, cancellationToken);

	public async Task LogForAsync(Guid? userId, string? userName, string action, string? entityType = null, string? entityId = null, object? data = null, CancellationToken cancellationToken = default)
	{
		db.Set<AuditLog>().Add(new AuditLog
		{
			UserId = userId,
			UserName = userName,
			Action = action,
			EntityType = entityType,
			EntityId = entityId,
			Data = data is null ? null : JsonSerializer.Serialize(data, Json),
			At = clock.GetUtcNow(),
			IpAddress = currentUser.IpAddress,
		});
		await db.SaveChangesAsync(cancellationToken);
	}
}
