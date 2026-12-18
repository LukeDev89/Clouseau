using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Quorum.Testing;

namespace Quorum.IntegrationTests.Infrastructure;

/// <summary>One API with its database for the whole collection (the collection's tests run serially and use unique names).</summary>
public sealed class ApiFixture : IAsyncLifetime
{
	public QuorumApiFactory Api { get; private set; } = null!;

	public async Task InitializeAsync()
	{
		var connection = await PostgresServer.CreateDatabaseAsync("quorum_it");
		Api = new QuorumApiFactory(connection);
		await Api.StartAsync();
		// Board connections belong to a team: the one of the Boards tests.
		await Api.WithDbAsync(async db =>
		{
			db.Add(new Quorum.Model.People.Team { Id = Boards.BoardTestKit.TeamId, Name = TestData.Unique("Equipo de tableros") });
			await db.SaveChangesAsync();
		});
	}

	public async Task DisposeAsync()
	{
		await Api.DisposeAsync();
		await PostgresServer.DropDatabaseAsync(Api.ConnectionString);
	}
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFixture>
{
	public const string Name = "api";
}

/// <summary>Reading of the API ProblemDetails.</summary>
public static class Problems
{
	public static async Task<(HttpStatusCode Status, string? Code, JsonElement Body)> ReadAsync(HttpResponseMessage response)
	{
		var body = await response.Content.ReadFromJsonAsync<JsonElement>();
		var code = body.ValueKind == JsonValueKind.Object && body.TryGetProperty("code", out var c) ? c.GetString() : null;
		return (response.StatusCode, code, body);
	}

	public static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
	{
		var (s, c, body) = await ReadAsync(response);
		Assert.True(s == status, $"Expected {(int)status} but got {(int)s}: {body}");
		Assert.Equal(code, c);
	}
}
