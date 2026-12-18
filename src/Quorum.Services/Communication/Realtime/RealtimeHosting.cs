using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Quorum.Contracts.Communication;

namespace Quorum.Services.Communication.Realtime;

/// <summary>
/// Browsers cannot send headers on a WebSocket: the JWT comes in the <c>access_token</c> query string parameter of the hub path. This
/// filter (registered by AddQuorumCommunication, runs before the authentication of Program.cs) moves it to the Authorization header and
/// removes it from the query string so the request log never shows it.
/// </summary>
public sealed class HubAccessTokenStartupFilter : IStartupFilter
{
	public const string QueryParameter = "access_token";

	public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
	{
		app.Use((context, nextMiddleware) =>
		{
			MoveAccessToken(context.Request);
			return nextMiddleware(context);
		});
		next(app);
	};

	internal static void MoveAccessToken(HttpRequest request)
	{
		if (!request.Path.StartsWithSegments(RealtimeHub.Path, StringComparison.OrdinalIgnoreCase)
			|| !request.Query.TryGetValue(QueryParameter, out var token) || string.IsNullOrWhiteSpace(token))
			return;
		if (string.IsNullOrEmpty(request.Headers.Authorization))
			request.Headers.Authorization = "Bearer " + token;
		var rest = request.Query.Where(q => !string.Equals(q.Key, QueryParameter, StringComparison.OrdinalIgnoreCase))
			.SelectMany(q => q.Value.Select(v => new KeyValuePair<string, string?>(q.Key, v)));
		request.QueryString = QueryString.Create(rest);
	}
}

/// <summary>Marks the hub as mapped so <see cref="RealtimeEndpoints.MapQuorumCommunication"/> can be called more than once.</summary>
public sealed class HubMappingMarker
{
	private int _mapped;

	internal bool TryMark() => Interlocked.Exchange(ref _mapped, 1) == 0;
}

public static class RealtimeEndpoints
{
	/// <summary>
	/// Maps the real time hub at <see cref="RealtimeHub.Path"/> (authenticated). Idempotent. Call it from Program.cs after
	/// <c>app.MapControllers()</c>: <c>app.MapQuorumCommunication();</c>.
	/// </summary>
	public static IEndpointRouteBuilder MapQuorumCommunication(this IEndpointRouteBuilder endpoints)
	{
		if (endpoints.ServiceProvider.GetService<HubMappingMarker>() is { } marker && !marker.TryMark())
			return endpoints;
		endpoints.MapHub<NotificationsHub>(RealtimeHub.Path).RequireAuthorization();
		return endpoints;
	}
}
