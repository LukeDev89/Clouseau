using System.Net;
using System.Net.Http.Json;
using Quorum.Contracts.Absences;
using Quorum.Contracts.Security;
using Quorum.IntegrationTests.Infrastructure;
using Quorum.Testing;

namespace Quorum.IntegrationTests.Settings;

/// <summary>The API answers the error texts (detail and validation messages) in the language of Accept-Language; Spanish by default.</summary>
[Collection(ApiCollection.Name)]
public class LocalizedErrorsTests(ApiFixture fixture)
{
	private readonly QuorumApiFactory _api = fixture.Api;

	private static LoginRequest Login(string user, string password) =>
		new() { UserName = user, Password = password, MachineId = TestSettings.MachineId };

	[Theory]
	[InlineData(null, "Usuario o contraseña incorrectos. Te quedan 4 intentos.")]
	[InlineData("es-AR", "Usuario o contraseña incorrectos. Te quedan 4 intentos.")]
	[InlineData("en-US", "Wrong user name or password. 4 attempts left.")]
	[InlineData("en", "Wrong user name or password. 4 attempts left.")]
	public async Task Business_errors_come_in_the_language_of_the_request(string? language, string expected)
	{
		var user = await _api.WithDbAsync(db => TestData.UserAsync(db));
		var client = _api.Anonymous();
		if (language is not null)
			client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(language);
		var response = await client.PostAsJsonAsync("/api/auth/login", Login(user.UserName, "otra-cosa-1"));
		var (status, code, body) = await Problems.ReadAsync(response);
		Assert.Equal(HttpStatusCode.Unauthorized, status);
		Assert.Equal("auth.invalidCredentialsWithAttempts", code);
		Assert.Equal(expected, body.GetProperty("detail").GetString());
	}

	[Fact]
	public async Task Validation_messages_come_in_english_when_asked()
	{
		var client = await _api.AdminAsync();
		client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en-US");
		var response = await client.PostAsJsonAsync("/api/absences/requests", new CreateAbsenceRequest { StartDate = new DateOnly(2026, 7, 13), EndDate = new DateOnly(2026, 7, 10) });
		var (status, code, body) = await Problems.ReadAsync(response);
		Assert.Equal(HttpStatusCode.BadRequest, status);
		Assert.Equal("general.validation", code);
		Assert.Equal("Some data is invalid.", body.GetProperty("detail").GetString());
		var messages = body.GetProperty("errors").EnumerateObject().SelectMany(p => p.Value.EnumerateArray()).Select(m => m.GetString()).ToList();
		Assert.Contains("Choose the absence type.", messages);
		Assert.Contains("The end date cannot be earlier than the start date.", messages);
	}

	[Fact]
	public async Task Unknown_api_routes_answer_a_localized_404()
	{
		var client = _api.Anonymous();
		client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en");
		var response = await client.GetAsync("/api/does-not-exist");
		var (status, code, body) = await Problems.ReadAsync(response);
		Assert.Equal(HttpStatusCode.NotFound, status);
		Assert.Equal("general.notFound", code);
		Assert.Equal("Not found.", body.GetProperty("detail").GetString());
	}
}
