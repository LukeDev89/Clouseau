using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Json;
using Bassline.AuthSDK.Models;
using Blazored.LocalStorage;
using Quorum.Contracts.Seguridad;

namespace Quorum.Web.Servicios;

/// <summary>
/// Tokens de la sesión y su renovación (patrón de Empiria). Es singleton: la página, el proveedor de autenticación y el
/// <see cref="AuthHeaderHandler"/> (otro scope del HttpClientFactory) comparten el candado; dos renovaciones a la vez con el mismo refresh token
/// la API las toma como reuso y cierra la sesión.
/// <list type="bullet">
/// <item>El JWT (corto) queda en localStorage: una recarga o una pestaña nueva siguen en la sesión.</item>
/// <item>Con «Recordarme» el refresh token va a localStorage; sin él queda en memoria y la sesión muere al cerrar la pestaña.</item>
/// <item>La renovación va firmada por el navegador (cliente <see cref="ApiClient"/>) y lleva el MachineId del puesto.</item>
/// </list>
/// </summary>
public sealed class AuthSession(ILocalStorageService storage, IHttpClientFactory httpClients, BasslineAuthConfig authConfig)
{
	/// <summary>Cliente HTTP de la API con la firma de dispositivo del login y del refresco (registrado en Program.cs).</summary>
	public const string ApiClient = "QuorumApi";

	public const string TokenKey = "quorum_token";
	public const string RefreshTokenKey = "quorum_refresh";
	public const string RememberedLoginKey = "quorum_login";

	private static readonly TimeSpan RenewMargin = TimeSpan.FromSeconds(60);

	private readonly SemaphoreSlim _lock = new(1, 1);
	private string? _memoryRefreshToken;

	/// <summary>Identificador del puesto (navegador) para el login y la renovación.</summary>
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

	/// <summary>Reemplaza el JWT (por ejemplo, después de cambiar la contraseña) sin tocar el refresh token.</summary>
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

	/// <summary>JWT para usar ahora; si venció (o está por vencer) y hay refresh token, lo renueva. Rechazo de la API: borra la sesión.</summary>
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

	/// <summary>Fuerza una renovación (por ejemplo, para recibir permisos nuevos). Devuelve el JWT nuevo o null.</summary>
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
			// Sin conexión: se conserva el refresh token para el próximo intento.
		}
		catch (TaskCanceledException)
		{
			// Tiempo agotado: igual que sin conexión.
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
