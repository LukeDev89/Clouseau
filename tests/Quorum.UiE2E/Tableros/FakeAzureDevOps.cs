using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Quorum.UiE2E.Tableros;

/// <summary>
/// Minimal Azure DevOps organization (Kestrel on 127.0.0.1, random port) for the UI flow: one project, two work items and the current sprint.
/// The API calls it through its named HTTP client as it would call dev.azure.com.
/// </summary>
public sealed class FakeAzureDevOps : IAsyncDisposable
{
	public const string Organization = "bassline-ui";
	public const string ProjectId = "6ce954b1-ce1f-45d1-b94d-e6bf2464ba2c";
	public const string Pat = "pat-ui-secreto";

	private readonly WebApplication _app;

	public string BaseUrl { get; private set; } = string.Empty;

	public string OrganizationUrl => $"{BaseUrl}/{Organization}";

	private FakeAzureDevOps()
	{
		var builder = WebApplication.CreateSlimBuilder();
		builder.WebHost.UseUrls("http://127.0.0.1:0");
		builder.Logging.ClearProviders();
		_app = builder.Build();
		_app.Run(HandleAsync);
	}

	public static async Task<FakeAzureDevOps> StartAsync()
	{
		var host = new FakeAzureDevOps();
		await host._app.StartAsync();
		host.BaseUrl = host._app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First().TrimEnd('/');
		return host;
	}

	private static async Task HandleAsync(HttpContext context)
	{
		var path = context.Request.Path.Value ?? string.Empty;
		var expected = "Basic " + Convert.ToBase64String(System.Text.Encoding.ASCII.GetBytes(":" + Pat));
		if (context.Request.Headers.Authorization != expected)
		{
			context.Response.StatusCode = 401;
			return;
		}
		string body;
		if (path.EndsWith("/_apis/projects", StringComparison.Ordinal))
			body = $$"""{"count":1,"value":[{"id":"{{ProjectId}}","name":"Quorum UI","state":"wellFormed","revision":411,"visibility":"private"}]}""";
		else if (path.EndsWith("/_apis/wit/wiql", StringComparison.Ordinal))
			body = """{"queryType":"flat","workItems":[{"id":501},{"id":502}]}""";
		else if (path.EndsWith("/_apis/wit/workitemsbatch", StringComparison.Ordinal))
		{
			using var doc = await JsonDocument.ParseAsync(context.Request.Body);
			var ids = doc.RootElement.GetProperty("ids").EnumerateArray().Select(e => e.GetInt32());
			body = $$"""{"count":2,"value":[{{string.Join(",", ids.Select(Item))}}]}""";
		}
		else if (path.Contains("/_apis/wit/classificationnodes/Iterations", StringComparison.Ordinal))
		{
			var today = DateTime.UtcNow.Date;
			body = $$$"""
				{"id":1,"name":"Quorum UI","structureType":"iteration","hasChildren":true,"path":"\\Quorum UI\\Iteration",
				 "children":[{"id":3,"name":"Sprint 7","structureType":"iteration","hasChildren":false,"path":"\\Quorum UI\\Iteration\\Sprint 7",
				   "attributes":{"startDate":"{{{today.AddDays(-3).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}}}T00:00:00Z","finishDate":"{{{today.AddDays(7).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}}}T00:00:00Z"}}]}
				""";
		}
		else
		{
			context.Response.StatusCode = 404;
			return;
		}
		context.Response.ContentType = "application/json; charset=utf-8";
		await context.Response.WriteAsync(body);
	}

	private static string Item(int id) => $$$"""
		{"id":{{{id}}},"rev":3,"fields":{"System.Id":{{{id}}},"System.IterationPath":"Quorum UI\\Sprint 7","System.WorkItemType":"Task","System.State":"Active",
		 "System.Title":"Tarea de la interfaz {{{id}}}","System.ChangedDate":"2026-12-09T14:30:12.45Z",
		 "Microsoft.VSTS.Scheduling.OriginalEstimate":8.0,"Microsoft.VSTS.Scheduling.RemainingWork":5.0,"Microsoft.VSTS.Scheduling.CompletedWork":3.0}}
		""";

	public async ValueTask DisposeAsync()
	{
		await _app.StopAsync();
		await _app.DisposeAsync();
	}
}
