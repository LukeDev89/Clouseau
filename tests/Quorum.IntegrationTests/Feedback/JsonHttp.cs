using System.Net.Http.Json;

namespace Quorum.IntegrationTests.Feedback;

/// <summary>JSON calls that fail with the response body, to read the API error in the test output.</summary>
internal static class JsonHttp
{
	public static async Task<T> GetOkAsync<T>(this HttpClient client, string url) => await ReadAsync<T>(await client.GetAsync(url));

	public static async Task<T> PostOkAsync<T>(this HttpClient client, string url, object? body = null) =>
		await ReadAsync<T>(await client.PostAsJsonAsync(url, body ?? new { }));

	public static async Task<T> PutOkAsync<T>(this HttpClient client, string url, object body) => await ReadAsync<T>(await client.PutAsJsonAsync(url, body));

	public static async Task<T> ReadAsync<T>(HttpResponseMessage response)
	{
		if (!response.IsSuccessStatusCode)
			Assert.Fail($"{(int)response.StatusCode} {response.RequestMessage?.Method} {response.RequestMessage?.RequestUri}: {await response.Content.ReadAsStringAsync()}");
		return (await response.Content.ReadFromJsonAsync<T>())!;
	}
}
