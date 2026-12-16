using System.Collections.Concurrent;
using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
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
/// every request. It sits behind the real <see cref="BoardRetryHandler"/>, as in production.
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

	/// <summary>IHttpClientFactory whose clients go through the retry handler and then this fake.</summary>
	public IHttpClientFactory Factory(int maxRetries = 2) => new Clients(this, maxRetries);

	private sealed class Clients(FakeBoardServer server, int maxRetries) : IHttpClientFactory
	{
		public HttpClient CreateClient(string name)
		{
			var options = Options.Create(new BoardsOptions { MaxRetries = maxRetries, RetryBaseDelayMilliseconds = 0 });
			var retry = new BoardRetryHandler(options, NullLogger<BoardRetryHandler>.Instance) { InnerHandler = server };
			return new HttpClient(retry, disposeHandler: false);
		}
	}
}
