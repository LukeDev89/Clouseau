using System.Collections.Concurrent;
using System.Net;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Quorum.Services.Tableros.Providers;

namespace Quorum.UnitTests.Tableros;

/// <summary>Request received by the fake board (body already read).</summary>
public sealed record FakeRequest(HttpMethod Method, string PathAndQuery, string Body, string? Authorization, string? ContentType)
{
	public string Path => PathAndQuery.Split('?')[0];
}

/// <summary>
/// Fake board HTTP server in memory: routes by method + path prefix to canned responses (real JSON samples of Azure DevOps and Jira) and records
/// every request. It sits behind the real resilience pipeline (<see cref="BoardResilience"/>), as in production.
/// </summary>
public sealed class FakeBoardServer : HttpMessageHandler
{
	private readonly List<(HttpMethod Method, Func<FakeRequest, bool> Match, Func<FakeRequest, HttpResponseMessage> Respond)> _routes = [];

	public ConcurrentQueue<FakeRequest> Requests { get; } = new();

	public FakeBoardServer On(HttpMethod method, string pathPrefix, Func<FakeRequest, HttpResponseMessage> respond)
	{
		_routes.Add((method, r => r.Path.StartsWith(pathPrefix, StringComparison.Ordinal), respond));
		return this;
	}

	public FakeBoardServer OnJson(HttpMethod method, string pathPrefix, string json) => On(method, pathPrefix, _ => Json(json));

	public FakeBoardServer On(HttpMethod method, Func<FakeRequest, bool> match, Func<FakeRequest, HttpResponseMessage> respond)
	{
		_routes.Add((method, match, respond));
		return this;
	}

	public static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK) =>
		new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

	public IEnumerable<FakeRequest> To(string pathFragment) => Requests.Where(r => r.Path.Contains(pathFragment, StringComparison.Ordinal));

	protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
	{
		var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
		var fake = new FakeRequest(request.Method, request.RequestUri!.PathAndQuery, body, request.Headers.Authorization?.ToString(),
			request.Content?.Headers.ContentType?.MediaType);
		Requests.Enqueue(fake);
		foreach (var (method, match, respond) in _routes)
		{
			if (method == request.Method && match(fake))
				return respond(fake);
		}
		return Json("""{"message":"not found"}""", HttpStatusCode.NotFound);
	}

	/// <summary>IHttpClientFactory whose clients go through the board resilience pipeline and then this fake.</summary>
	public IHttpClientFactory Factory(int maxRetries = 2)
	{
		var services = new ServiceCollection();
		services.AddLogging();
		services.AddSingleton(Options.Create(new BoardsOptions { MaxRetries = maxRetries, RetryBaseDelayMilliseconds = 0 }));
		foreach (var name in new[] { BoardHttpClients.AzureDevOps, BoardHttpClients.Jira })
			services.AddHttpClient(name).ConfigurePrimaryHttpMessageHandler(() => new NonDisposing(this)).AddBoardResilience();
		return services.BuildServiceProvider().GetRequiredService<IHttpClientFactory>();
	}

	/// <summary>The factory disposes its handlers; the fake lives as long as the test.</summary>
	private sealed class NonDisposing(FakeBoardServer server) : DelegatingHandler(server)
	{
		protected override void Dispose(bool disposing)
		{
			// The inner fake is shared: not disposed here.
		}
	}
}
