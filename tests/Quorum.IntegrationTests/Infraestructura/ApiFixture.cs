using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Quorum.Testing;

namespace Quorum.IntegrationTests.Infraestructura;

/// <summary>Una API con su base para toda la colección (las pruebas de la colección corren en serie y usan nombres únicos).</summary>
public sealed class ApiFixture : IAsyncLifetime
{
	public QuorumApiFactory Api { get; private set; } = null!;

	public async Task InitializeAsync()
	{
		var connection = await PostgresServer.CreateDatabaseAsync("quorum_it");
		Api = new QuorumApiFactory(connection);
		await Api.StartAsync();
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

/// <summary>Lectura del ProblemDetails de la API.</summary>
public static class Problemas
{
	public static async Task<(HttpStatusCode Status, string? Code, JsonElement Body)> LeerAsync(HttpResponseMessage response)
	{
		var body = await response.Content.ReadFromJsonAsync<JsonElement>();
		var code = body.ValueKind == JsonValueKind.Object && body.TryGetProperty("code", out var c) ? c.GetString() : null;
		return (response.StatusCode, code, body);
	}

	public static async Task AssertProblemaAsync(HttpResponseMessage response, HttpStatusCode status, string code)
	{
		var (s, c, body) = await LeerAsync(response);
		Assert.True(s == status, $"Se esperaba {(int)status} y llegó {(int)s}: {body}");
		Assert.Equal(code, c);
	}
}
