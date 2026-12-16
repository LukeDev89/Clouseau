using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using Quorum.Contracts.Errors;
using Quorum.Model.Security;

namespace Quorum.Services.Security;

/// <summary>Security options (section <c>Security</c> of appsettings).</summary>
public sealed class SecurityOptions
{
	public const string SectionName = "Security";

	/// <summary>Consecutive failed attempts before locking the user.</summary>
	public int MaxFailedAttempts { get; set; } = 5;
	public int LockoutMinutes { get; set; } = 15;

	/// <summary>JWT lifetime. Short: the session continues with the refresh token.</summary>
	public int AccessTokenMinutes { get; set; } = 15;

	/// <summary>Duration of a session without "RememberMe".</summary>
	public int SessionHours { get; set; } = 12;

	/// <summary>Duration of a session with "RememberMe".</summary>
	public int RememberMeDays { get; set; } = 30;

	public int PasswordResetMinutes { get; set; } = 60;
	public int PasswordMinLength { get; set; } = 8;

	/// <summary>Public URL of the web app (for the links in e-mails). Empty = the one of the request.</summary>
	public string? PublicBaseUrl { get; set; }
}

/// <summary>Password hashing with BCrypt (own salt per user).</summary>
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

/// <summary>Password policy: minimum length, at least one letter and one digit.</summary>
public static class PasswordPolicy
{
	public static bool IsValid(string? password, int minLength) =>
		password is not null && password.Length >= minLength && password.Any(char.IsLetter) && password.Any(char.IsDigit);

	public static void Ensure(string? password, int minLength)
	{
		if (!IsValid(password, minLength))
			throw new ValidationRuleException($"La contraseña debe tener al menos {minLength} caracteres, con letras y números.", ErrorCodes.Auth.WeakPassword, minLength);
	}

	/// <summary>Random password that meets the policy (for new users and resets without a given password).</summary>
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

/// <summary>Opaque tokens (refresh and recovery): handed out only once and stored as their SHA-256.</summary>
public static class OpaqueTokens
{
	public static string Create() => WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

	public static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token ?? string.Empty)));
}

/// <summary>Builds the access JWT. Implemented by the API (signed with the auto-generated key).</summary>
public interface IAccessTokenFactory
{
	/// <summary>Returns the JWT and its expiration.</summary>
	(string Token, DateTimeOffset ExpiresAt) Create(User user, Guid sessionId, IReadOnlyCollection<string> roles, IReadOnlyCollection<string> permissions);
}

/// <summary>Audited actions of the core. Each module defines its own with its prefix ("hours.weekApproved").</summary>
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

/// <summary>Records sensitive actions in <see cref="AuditLog"/>.</summary>
public interface IAuditLogger
{
	/// <summary>Adds the record and saves (does not depend on another SaveChanges).</summary>
	Task LogAsync(string action, string? entityType = null, string? entityId = null, object? data = null, CancellationToken cancellationToken = default);

	/// <summary>Same, with an explicit user (failed login, workers).</summary>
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
