using System.Net;
using System.Net.Http.Headers;

namespace Quorum.Web.Servicios;

/// <summary>Agrega el JWT (renovándolo si hace falta) y avisa si la API rechaza la sesión.</summary>
public sealed class AuthHeaderHandler(AuthSession session, SesionVencida sesionVencida) : DelegatingHandler
{
	protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
	{
		var isAuth = request.RequestUri?.AbsolutePath.StartsWith("/api/auth/", StringComparison.OrdinalIgnoreCase) == true;
		var anonymousAuth = isAuth && request.RequestUri!.AbsolutePath.EndsWith("/login", StringComparison.OrdinalIgnoreCase)
			|| isAuth && request.RequestUri!.AbsolutePath.EndsWith("/refresh", StringComparison.OrdinalIgnoreCase);
		var hadSession = false;
		if (!anonymousAuth)
		{
			hadSession = await session.HasSessionAsync();
			var token = await session.GetValidTokenAsync();
			if (!string.IsNullOrWhiteSpace(token))
				request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
		}
		request.Headers.TryAddWithoutValidation("Cache-Control", "no-cache");
		var response = await base.SendAsync(request, cancellationToken);
		if (response.StatusCode == HttpStatusCode.Unauthorized && hadSession && !anonymousAuth)
			sesionVencida.Reportar();
		return response;
	}
}

/// <summary>Aviso de sesión rechazada por la API (revocada, usuario desactivado): el layout vuelve al login.</summary>
public sealed class SesionVencida
{
	public event Action? Vencio;

	public void Reportar() => Vencio?.Invoke();
}
