using System.Net;
using System.Net.Http.Headers;

namespace Quorum.Web.Services;

/// <summary>Adds the JWT (renewing it if needed) and reports if the API rejects the session.</summary>
public sealed class AuthHeaderHandler(AuthSession session, SessionExpired sessionExpired) : DelegatingHandler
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
			sessionExpired.Report();
		return response;
	}
}

/// <summary>Notice of a session rejected by the API (revoked, user deactivated): the layout goes back to the login.</summary>
public sealed class SessionExpired
{
	public event Action? Expired;

	public void Report() => Expired?.Invoke();
}
