using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using Quorum.Contracts.Errores;
using Quorum.Model.Seguridad;

namespace Quorum.Services.Seguridad;

/// <summary>Opciones de seguridad (sección <c>Seguridad</c> de appsettings).</summary>
public sealed class SecurityOptions
{
	public const string SectionName = "Seguridad";

	/// <summary>Intentos fallidos seguidos antes de bloquear el usuario.</summary>
	public int MaxFailedAttempts { get; set; } = 5;
	public int LockoutMinutes { get; set; } = 15;

	/// <summary>Vida del JWT. Corta: la sesión sigue con el refresh token.</summary>
	public int AccessTokenMinutes { get; set; } = 15;

	/// <summary>Duración de una sesión sin "Recordarme".</summary>
	public int SessionHours { get; set; } = 12;

	/// <summary>Duración de una sesión con "Recordarme".</summary>
	public int RememberMeDays { get; set; } = 30;

	public int PasswordResetMinutes { get; set; } = 60;
	public int PasswordMinLength { get; set; } = 8;

	/// <summary>URL pública de la web (para los enlaces de los correos). Vacía = la del pedido.</summary>
	public string? PublicBaseUrl { get; set; }
}

/// <summary>Hash de contraseñas con BCrypt (sal propia por usuario).</summary>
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

/// <summary>Política de contraseñas: largo mínimo, al menos una letra y un número.</summary>
public static class PasswordPolicy
{
	public static bool IsValid(string? password, int minLength) =>
		password is not null && password.Length >= minLength && password.Any(char.IsLetter) && password.Any(char.IsDigit);

	public static void Ensure(string? password, int minLength)
	{
		if (!IsValid(password, minLength))
			throw new ValidationRuleException($"La contraseña debe tener al menos {minLength} caracteres, con letras y números.", ErrorCodes.Auth.ContrasenaDebil, minLength);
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

/// <summary>Arma el JWT de acceso. Lo implementa la API (firma con la clave autogenerada).</summary>
public interface IAccessTokenFactory
{
	/// <summary>Devuelve el JWT y su vencimiento.</summary>
	(string Token, DateTimeOffset ExpiresAt) Create(User user, Guid sessionId, IReadOnlyCollection<string> roles, IReadOnlyCollection<string> permissions);
}

/// <summary>Acciones auditadas del núcleo. Cada módulo define las suyas con su prefijo ("horas.semanaAprobada").</summary>
public static class AuditActions
{
	public const string LoginOk = "auth.login";
	public const string LoginFallido = "auth.loginFallido";
	public const string UsuarioBloqueado = "auth.usuarioBloqueado";
	public const string Logout = "auth.logout";
	public const string RefreshReutilizado = "auth.refreshReutilizado";
	public const string ContrasenaCambiada = "auth.contrasenaCambiada";
	public const string RecuperacionPedida = "auth.recuperacionPedida";
	public const string ContrasenaRestablecida = "auth.contrasenaRestablecida";
	public const string SesionRevocada = "auth.sesionRevocada";
	public const string UsuarioCreado = "usuarios.creado";
	public const string UsuarioModificado = "usuarios.modificado";
	public const string UsuarioDesbloqueado = "usuarios.desbloqueado";
	public const string ContrasenaBlanqueada = "usuarios.contrasenaBlanqueada";
	public const string SesionesRevocadas = "usuarios.sesionesRevocadas";
	public const string RolCreado = "roles.creado";
	public const string RolModificado = "roles.modificado";
	public const string RolEliminado = "roles.eliminado";
	public const string EmpresaModificada = "sistema.empresaModificada";
	public const string CorreoModificado = "sistema.correoModificado";
	public const string CotizacionCargada = "sistema.cotizacionCargada";
	public const string CotizacionEliminada = "sistema.cotizacionEliminada";
}

/// <summary>Registro de acciones sensibles en <see cref="AuditLog"/>.</summary>
public interface IAuditLogger
{
	/// <summary>Agrega el registro y guarda (no depende de otro SaveChanges).</summary>
	Task LogAsync(string action, string? entityType = null, string? entityId = null, object? data = null, CancellationToken cancellationToken = default);

	/// <summary>Igual, con usuario explícito (login fallido, workers).</summary>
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
