using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Quorum.Contracts.Security;

namespace Quorum.Web.Services;

/// <summary>Authentication state from the JWT (claims: sub, username, name, pid, role, permission, mcp).</summary>
public sealed class JwtAuthStateProvider(AuthSession session) : AuthenticationStateProvider
{
	public const string NameClaim = "name";
	public const string RoleClaim = "role";
	public const string MustChangeClaim = "mcp";
	public const string PersonClaim = "pid";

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

	/// <summary>Renews the JWT (for example, after changing the password) and notifies the web.</summary>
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

/// <summary>User permissions in the web (to show or hide menus and buttons; the API enforces them anyway).</summary>
public static class PermissionExtensions
{
	public static bool Has(this ClaimsPrincipal? user, string permission) => user?.HasClaim(QuorumPermissions.ClaimType, permission) == true;

	public static bool HasAny(this ClaimsPrincipal? user, params string[] permissions) => permissions.Any(user.Has);

	/// <summary>
	/// The user is a person of the company (claim <c>pid</c>). A user that is not (the seed administrator, a service account) has no hours,
	/// absences, equipment or profile of its own: the web hides those sections and the API answers them with a "no person" error.
	/// </summary>
	public static bool HasPerson(this ClaimsPrincipal? user) => !string.IsNullOrEmpty(user?.FindFirst(JwtAuthStateProvider.PersonClaim)?.Value);

	/// <summary>Person of the user (claim <c>pid</c>), null for a user without one.</summary>
	public static Guid? PersonId(this ClaimsPrincipal? user) =>
		Guid.TryParse(user?.FindFirst(JwtAuthStateProvider.PersonClaim)?.Value, out var id) ? id : null;

	public static bool MustChangePassword(this ClaimsPrincipal? user) => user?.HasClaim(JwtAuthStateProvider.MustChangeClaim, "1") == true;

	public static string Name(this ClaimsPrincipal? user) =>
		user?.FindFirst(JwtAuthStateProvider.NameClaim)?.Value ?? user?.FindFirst("username")?.Value ?? string.Empty;

	public static string Initials(this ClaimsPrincipal? user)
	{
		var parts = user.Name().Split(' ', StringSplitOptions.RemoveEmptyEntries);
		return parts.Length switch
		{
			0 => "?",
			1 => parts[0][..1].ToUpperInvariant(),
			_ => (parts[0][..1] + parts[^1][..1]).ToUpperInvariant(),
		};
	}
}
