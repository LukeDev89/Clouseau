using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Quorum.Contracts.Seguridad;

namespace Quorum.Web.Servicios;

/// <summary>Estado de autenticación a partir del JWT (claims: sub, username, name, pid, role, permission, mcp).</summary>
public sealed class JwtAuthStateProvider(AuthSession session) : AuthenticationStateProvider
{
	public const string NameClaim = "name";
	public const string RoleClaim = "role";
	public const string DebeCambiarClaim = "mcp";

	private static readonly ClaimsPrincipal Anonymous = new(new ClaimsIdentity());

	public override async Task<AuthenticationState> GetAuthenticationStateAsync()
	{
		var token = await session.GetValidTokenAsync();
		if (string.IsNullOrWhiteSpace(token) || AuthSession.IsExpired(token) || Parse(token) is not { } identity)
			return new AuthenticationState(Anonymous);
		return new AuthenticationState(new ClaimsPrincipal(identity));
	}

	public async Task LoginAsync(LoginResponse login, bool remember, string userName)
	{
		await session.SaveLoginAsync(login, remember, userName);
		Notify(login.AccessToken);
	}

	/// <summary>Renueva el JWT (por ejemplo, después de cambiar la contraseña) y avisa a la web.</summary>
	public async Task RefreshAsync()
	{
		var token = await session.ForceRenewAsync();
		Notify(token);
	}

	public async Task LogoutAsync()
	{
		await session.ClearAsync();
		NotifyAuthenticationStateChanged(Task.FromResult(new AuthenticationState(Anonymous)));
	}

	private void Notify(string? token)
	{
		var user = token is not null && Parse(token) is { } identity ? new ClaimsPrincipal(identity) : Anonymous;
		NotifyAuthenticationStateChanged(Task.FromResult(new AuthenticationState(user)));
	}

	internal static ClaimsIdentity? Parse(string jwt)
	{
		try
		{
			var token = new JwtSecurityTokenHandler().ReadJwtToken(jwt);
			return new ClaimsIdentity(token.Claims, "jwt", NameClaim, RoleClaim);
		}
		catch (ArgumentException)
		{
			return null;
		}
	}
}

/// <summary>Permisos del usuario en la web (para mostrar u ocultar menús y botones; la API igual los exige).</summary>
public static class PermisosExtensions
{
	public static bool Tiene(this ClaimsPrincipal? user, string permiso) => user?.HasClaim(QuorumPermissions.ClaimType, permiso) == true;

	public static bool TieneAlguno(this ClaimsPrincipal? user, params string[] permisos) => permisos.Any(user.Tiene);

	public static bool DebeCambiarContrasena(this ClaimsPrincipal? user) => user?.HasClaim(JwtAuthStateProvider.DebeCambiarClaim, "1") == true;

	public static string Nombre(this ClaimsPrincipal? user) =>
		user?.FindFirst(JwtAuthStateProvider.NameClaim)?.Value ?? user?.FindFirst("username")?.Value ?? string.Empty;

	public static string Iniciales(this ClaimsPrincipal? user)
	{
		var parts = user.Nombre().Split(' ', StringSplitOptions.RemoveEmptyEntries);
		return parts.Length switch
		{
			0 => "?",
			1 => parts[0][..1].ToUpperInvariant(),
			_ => (parts[0][..1] + parts[^1][..1]).ToUpperInvariant(),
		};
	}
}
