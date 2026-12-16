using System.Collections.Concurrent;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Quorum.IntegrationTests.Tableros;

/// <summary>Request received by the fake board.</summary>
public sealed record BoardRequest(string Method, string Path, string Query, string Body, string? Authorization);

/// <summary>Canned answer of the fake board.</summary>
public sealed record BoardResponse(int Status, string Body, IReadOnlyDictionary<string, string>? Headers = null)
{
	public static BoardResponse Json(string body, int status = 200) => new(status, body);
}

/// <summary>
/// Real HTTP server (Kestrel on 127.0.0.1, random port) that plays Azure DevOps or Jira for the API under test: the API calls it through its
/// named HTTP clients exactly as it would call the real board. Routes by method + path prefix; records every request.
/// </summary>
public sealed class FakeBoardHost : IAsyncDisposable
{
	private readonly WebApplication _app;
	private readonly List<(string Method, string Prefix, Func<BoardRequest, BoardResponse> Respond)> _routes = [];

	public ConcurrentQueue<BoardRequest> Requests { get; } = new();

	public string BaseUrl { get; private set; } = string.Empty;

	private FakeBoardHost()
	{
		var builder = WebApplication.CreateSlimBuilder();
		builder.WebHost.UseUrls("http://127.0.0.1:0");
		builder.Logging.ClearProviders();
		_app = builder.Build();
		_app.Run(HandleAsync);
	}

	public static async Task<FakeBoardHost> StartAsync()
	{
		var host = new FakeBoardHost();
		await host._app.StartAsync();
		host.BaseUrl = host._app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First().TrimEnd('/');
		return host;
	}

	public FakeBoardHost On(string method, string pathPrefix, Func<BoardRequest, BoardResponse> respond)
	{
		lock (_routes)
			_routes.Insert(0, (method, pathPrefix, respond));
		return this;
	}

	public FakeBoardHost OnJson(string method, string pathPrefix, string json) => On(method, pathPrefix, _ => BoardResponse.Json(json));

	public IReadOnlyList<BoardRequest> To(string method, string pathFragment) =>
		Requests.Where(r => r.Method == method && r.Path.Contains(pathFragment, StringComparison.Ordinal)).ToList();

	private async Task HandleAsync(HttpContext context)
	{
		using var reader = new StreamReader(context.Request.Body, Encoding.UTF8);
		var body = await reader.ReadToEndAsync();
		var request = new BoardRequest(context.Request.Method, context.Request.Path.Value ?? string.Empty, context.Request.QueryString.Value ?? string.Empty, body,
			context.Request.Headers.Authorization.ToString());
		Requests.Enqueue(request);
		Func<BoardRequest, BoardResponse>? handler;
		lock (_routes)
			handler = _routes.FirstOrDefault(r => r.Method == request.Method && request.Path.StartsWith(r.Prefix, StringComparison.Ordinal)).Respond;
		var response = handler?.Invoke(request) ?? new BoardResponse(404, """{"message":"not found"}""");
		context.Response.StatusCode = response.Status;
		foreach (var (name, value) in response.Headers ?? new Dictionary<string, string>())
			context.Response.Headers[name] = value;
		if (response.Status != 204)
		{
			context.Response.ContentType = "application/json; charset=utf-8";
			await context.Response.WriteAsync(response.Body);
		}
	}

	public async ValueTask DisposeAsync()
	{
		await _app.StopAsync();
		await _app.DisposeAsync();
	}
}
