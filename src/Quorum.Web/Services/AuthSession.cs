using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Json;
using Bassline.AuthSDK.Models;
using Blazored.LocalStorage;
using Quorum.Contracts.Security;

namespace Quorum.Web.Services;

/// <summary>
/// Session tokens and their renewal (Empiria pattern). It is a singleton: the page, the authentication provider and the
/// <see cref="AuthHeaderHandler"/> (another HttpClientFactory scope) share the lock; two simultaneous renewals with the same refresh token
/// are taken by the API as reuse and it closes the session.
/// <list type="bullet">
/// <item>The JWT (short-lived) stays in localStorage: a reload or a new tab stay in the session.</item>
/// <item>With "RememberMe" the refresh token goes to localStorage; without it, it stays in memory and the session dies when the tab is closed.</item>
/// <item>The renewal is signed by the browser (client <see cref="ApiClient"/>) and carries the seat's MachineId.</item>
/// </list>
/// </summary>
public sealed class AuthSession(ILocalStorageService storage, IHttpClientFactory httpClients, BasslineAuthConfig authConfig)
{
	/// <summary>API HTTP client with the device signature of the login and the refresh (registered in Program.cs).</summary>
	public const string ApiClient = "QuorumApi";

	public const string TokenKey = "quorum_token";
	public const string RefreshTokenKey = "quorum_refresh";
	public const string RememberedLoginKey = "quorum_login";

	private static readonly TimeSpan RenewMargin = TimeSpan.FromSeconds(60);

	private readonly SemaphoreSlim _lock = new(1, 1);
	private string? _memoryRefreshToken;

	/// <summary>Seat (browser) identifier for the login and the renewal.</summary>
	public string? MachineId => authConfig.MachineIdOverride;

	public async Task SaveLoginAsync(LoginResponse login, bool remember, string? userName)
	{
		await storage.SetItemAsStringAsync(TokenKey, login.AccessToken);
		if (remember)
		{
			await storage.SetItemAsStringAsync(RefreshTokenKey, login.RefreshToken);
			_memoryRefreshToken = null;
			if (userName is not null)
				await storage.SetItemAsStringAsync(RememberedLoginKey, userName);
		}
		else
		{
			await storage.RemoveItemAsync(RefreshTokenKey);
			await storage.RemoveItemAsync(RememberedLoginKey);
			_memoryRefreshToken = login.RefreshToken;
		}
	}

	/// <summary>Replaces the JWT (for example, after changing the password) without touching the refresh token.</summary>
	public Task ReplaceAccessTokenAsync(string accessToken) => storage.SetItemAsStringAsync(TokenKey, accessToken).AsTask();

	public async Task ClearAsync()
	{
		_memoryRefreshToken = null;
		await storage.RemoveItemAsync(TokenKey);
		await storage.RemoveItemAsync(RefreshTokenKey);
	}

	public Task<string?> GetRememberedLoginAsync() => ReadAsync(RememberedLoginKey);

	public async Task<string?> GetRefreshTokenAsync() => await ReadAsync(RefreshTokenKey) ?? _memoryRefreshToken;

	public async Task<bool> HasSessionAsync() => await ReadAsync(TokenKey) is not null || await GetRefreshTokenAsync() is not null;

	/// <summary>JWT to use now; if it expired (or is about to) and there is a refresh token, it renews it. Rejection by the API: clears the session.</summary>
	public async Task<string?> GetValidTokenAsync()
	{
		var token = await ReadAsync(TokenKey);
		if (token is not null && !NeedsRenewal(token))
			return token;

		await _lock.WaitAsync();
		try
		{
			token = await ReadAsync(TokenKey);
			if (token is not null && !NeedsRenewal(token))
				return token;
			return await RenewAsync(token);
		}
		finally
		{
			_lock.Release();
		}
	}

	/// <summary>Forces a renewal (for example, to receive new permissions). Returns the new JWT or null.</summary>
	public async Task<string?> ForceRenewAsync()
	{
		await _lock.WaitAsync();
		try
		{
			return await RenewAsync(await ReadAsync(TokenKey));
		}
		finally
		{
			_lock.Release();
		}
	}

	private async Task<string?> RenewAsync(string? current)
	{
		var remembered = await ReadAsync(RefreshTokenKey);
		var refreshToken = remembered ?? _memoryRefreshToken;
		if (string.IsNullOrEmpty(refreshToken))
			return current is not null && IsExpired(current) ? null : current;

		try
		{
			using var http = httpClients.CreateClient(ApiClient);
			using var response = await http.PostAsJsonAsync("api/auth/refresh", new RefreshRequest { RefreshToken = refreshToken, MachineId = MachineId });
			if (response.IsSuccessStatusCode && await response.Content.ReadFromJsonAsync<LoginResponse>() is { } renewed)
			{
				await storage.SetItemAsStringAsync(TokenKey, renewed.AccessToken);
				if (remembered is not null)
					await storage.SetItemAsStringAsync(RefreshTokenKey, renewed.RefreshToken);
				else
					_memoryRefreshToken = renewed.RefreshToken;
				return renewed.AccessToken;
			}
			if ((int)response.StatusCode is 400 or 401 or 403)
			{
				await ClearAsync();
				return null;
			}
		}
		catch (HttpRequestException)
		{
			// No connection: the refresh token is kept for the next attempt.
		}
		catch (TaskCanceledException)
		{
			// Timeout: same as no connection.
		}
		return current is not null && IsExpired(current) ? null : current;
	}

	private async Task<string?> ReadAsync(string key)
	{
		var value = (await storage.GetItemAsStringAsync(key))?.Trim('"');
		return string.IsNullOrWhiteSpace(value) ? null : value;
	}

	private static bool NeedsRenewal(string jwt) => ExpiresAt(jwt) is { } exp && exp - RenewMargin <= DateTimeOffset.UtcNow;

	public static bool IsExpired(string jwt) => ExpiresAt(jwt) is { } exp && exp <= DateTimeOffset.UtcNow;

	private static DateTimeOffset? ExpiresAt(string jwt)
	{
		try
		{
			return new JwtSecurityTokenHandler().ReadJwtToken(jwt).ValidTo is var valid && valid > DateTime.MinValue
				? new DateTimeOffset(valid, TimeSpan.Zero)
				: null;
		}
		catch (ArgumentException)
		{
			return null;
		}
	}
}
