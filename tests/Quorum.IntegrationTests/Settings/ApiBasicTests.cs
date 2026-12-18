using System.Net;
using System.Net.Http.Json;
using Quorum.Contracts.Settings;
using Quorum.IntegrationTests.Infrastructure;
using Quorum.Testing;

namespace Quorum.IntegrationTests.Settings;

[Collection(ApiCollection.Name)]
public class ApiBasicTests(ApiFixture fixture)
{
	private readonly QuorumApiFactory _api = fixture.Api;

	[Fact]
	public async Task Health_responds_without_session()
	{
		Assert.Equal(HttpStatusCode.OK, (await _api.Anonymous().GetAsync("/health")).StatusCode);
	}

	[Fact]
	public async Task License_exposes_the_sdk_delegated_server_endpoints()
	{
		var anonymous = _api.Anonymous();
		Assert.Equal(HttpStatusCode.OK, (await anonymous.GetAsync("/api/bassline/license/status")).StatusCode);
		// With the SDK development bypass the seat renews its session without Bassline.
		var session = await anonymous.PostAsJsonAsync("/api/License/device-session", new { machineId = TestSettings.MachineId });
		Assert.Equal(HttpStatusCode.OK, session.StatusCode);
		Assert.Contains("\"success\":true", await session.Content.ReadAsStringAsync());
		// Server activation is only for its administrator (or from the server machine itself).
		Assert.NotEqual(HttpStatusCode.NotFound, (await anonymous.PostAsJsonAsync("/api/License/server/activate", new { activationKey = "" })).StatusCode);
	}

	[Fact]
	public async Task Unknown_api_route_returns_404_with_code()
	{
		var admin = await _api.AdminAsync();
		await Problems.AssertProblemAsync(await admin.GetAsync("/api/no-existe"), HttpStatusCode.NotFound, "general.notFound");
	}

	[Fact]
	public async Task Company_is_read_and_updated()
	{
		var admin = await _api.AdminAsync();
		var company = (await admin.GetFromJsonAsync<CompanyProfileDto>("/api/system/company"))!;
		var originalWorkday = company.WorkdayHours;
		company.Name = "Bassline Pruebas";
		company.WorkdayHours = 7.5m;
		var updated = await admin.PutAsJsonAsync("/api/system/company", company);
		Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
		var again = (await admin.GetFromJsonAsync<CompanyProfileDto>("/api/system/company"))!;
		Assert.Equal("Bassline Pruebas", again.Name);
		Assert.Equal(7.5m, again.WorkdayHours);
		Assert.Equal(5, again.WorkWeek.Count);

		// The database is shared by the whole run: the workday goes back so the hours tests keep their 8 h days.
		again.WorkdayHours = originalWorkday;
		Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync("/api/system/company", again)).StatusCode);
	}

	[Fact]
	public async Task Exchange_rates_update_from_provider_and_load_manually()
	{
		var admin = await _api.AdminAsync();
		_api.ExchangeRates.Rates["USD"] = 1234.5m;
		var result = (await (await admin.PostAsync("/api/system/exchange-rates/refresh", null)).Content.ReadFromJsonAsync<CurrencyUpdateResult>())!;
		Assert.Null(result.Error);
		Assert.True(result.Updated >= 1);

		var manual = await admin.PostAsJsonAsync("/api/system/exchange-rates", new SaveCurrencyRateRequest { Date = new DateOnly(2026, 1, 2), FromCurrency = "USD", ToCurrency = "ARS", Rate = 1000m });
		Assert.Equal(HttpStatusCode.OK, manual.StatusCode);
		var list = (await admin.GetFromJsonAsync<Quorum.Contracts.Common.PagedResult<CurrencyRateDto>>("/api/system/exchange-rates?pageSize=50"))!;
		Assert.Contains(list.Items, r => r.Rate == 1000m && r.Source == "Manual");
		Assert.Contains(list.Items, r => r.Rate == 1234.5m && r.Source == "DolarApi");
	}

	[Fact]
	public async Task Mail_settings_store_the_encrypted_password_and_send_the_test()
	{
		var admin = await _api.AdminAsync();
		var save = await admin.PutAsJsonAsync("/api/system/mail", new MailSettingsDto
		{
			Provider = "Smtp", Host = "smtp.quorum.test", Port = 587, User = "quorum", Password = "secreto-smtp", FromAddress = "quorum@quorum.test", FromName = "Quorum",
		});
		Assert.Equal(HttpStatusCode.OK, save.StatusCode);
		var read = (await admin.GetFromJsonAsync<MailSettingsDto>("/api/system/mail"))!;
		Assert.True(read.HasPassword);
		Assert.Null(read.Password);
		var stored = await _api.WithDbAsync(db => Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.SingleAsync(db.Set<Quorum.Model.Settings.MailSettings>()));
		Assert.NotEqual("secreto-smtp", stored.EncryptedPassword);

		var test = (await (await admin.PostAsJsonAsync("/api/system/mail/test", new SendTestMailRequest { To = "destino@quorum.test" })).Content.ReadFromJsonAsync<SendTestMailResponse>())!;
		Assert.True(test.Success, test.Error);
		Assert.Contains(_api.Mail.Sent, m => m.To.Any(t => t.Address == "destino@quorum.test"));
	}
}
