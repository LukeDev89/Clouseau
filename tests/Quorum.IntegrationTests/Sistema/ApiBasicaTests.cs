using System.Net;
using System.Net.Http.Json;
using Quorum.Contracts.Sistema;
using Quorum.IntegrationTests.Infraestructura;
using Quorum.Testing;

namespace Quorum.IntegrationTests.Sistema;

[Collection(ApiCollection.Name)]
public class ApiBasicaTests(ApiFixture fixture)
{
	private readonly QuorumApiFactory _api = fixture.Api;

	[Fact]
	public async Task Health_responde_sin_sesion()
	{
		Assert.Equal(HttpStatusCode.OK, (await _api.Anonymous().GetAsync("/health")).StatusCode);
	}

	[Fact]
	public async Task La_licencia_publica_los_endpoints_del_servidor_delegado_del_sdk()
	{
		var anonymous = _api.Anonymous();
		Assert.Equal(HttpStatusCode.OK, (await anonymous.GetAsync("/api/bassline/license/status")).StatusCode);
		// Con el salto de desarrollo del SDK el puesto renueva su sesión sin Bassline.
		var session = await anonymous.PostAsJsonAsync("/api/License/device-session", new { machineId = TestSettings.MachineId });
		Assert.Equal(HttpStatusCode.OK, session.StatusCode);
		Assert.Contains("\"success\":true", await session.Content.ReadAsStringAsync());
		// La activación del servidor es solo para su administrador (o desde el propio equipo servidor).
		Assert.NotEqual(HttpStatusCode.NotFound, (await anonymous.PostAsJsonAsync("/api/License/server/activate", new { activationKey = "" })).StatusCode);
	}

	[Fact]
	public async Task Una_ruta_de_api_inexistente_es_404_con_codigo()
	{
		var admin = await _api.AdminAsync();
		await Problemas.AssertProblemaAsync(await admin.GetAsync("/api/no-existe"), HttpStatusCode.NotFound, "general.noEncontrado");
	}

	[Fact]
	public async Task La_empresa_se_lee_y_se_actualiza()
	{
		var admin = await _api.AdminAsync();
		var empresa = (await admin.GetFromJsonAsync<CompanyProfileDto>("/api/sistema/empresa"))!;
		empresa.Name = "Bassline Pruebas";
		empresa.WorkdayHours = 7.5m;
		var updated = await admin.PutAsJsonAsync("/api/sistema/empresa", empresa);
		Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
		var again = (await admin.GetFromJsonAsync<CompanyProfileDto>("/api/sistema/empresa"))!;
		Assert.Equal("Bassline Pruebas", again.Name);
		Assert.Equal(7.5m, again.WorkdayHours);
		Assert.Equal(5, again.WorkWeek.Count);
	}

	[Fact]
	public async Task Las_cotizaciones_se_actualizan_del_proveedor_y_se_cargan_a_mano()
	{
		var admin = await _api.AdminAsync();
		_api.ExchangeRates.Rates["USD"] = 1234.5m;
		var result = (await (await admin.PostAsync("/api/sistema/cotizaciones/actualizar", null)).Content.ReadFromJsonAsync<CurrencyUpdateResult>())!;
		Assert.Null(result.Error);
		Assert.True(result.Updated >= 1);

		var manual = await admin.PostAsJsonAsync("/api/sistema/cotizaciones", new SaveCurrencyRateRequest { Date = new DateOnly(2026, 1, 2), FromCurrency = "USD", ToCurrency = "ARS", Rate = 1000m });
		Assert.Equal(HttpStatusCode.OK, manual.StatusCode);
		var list = (await admin.GetFromJsonAsync<Quorum.Contracts.Comun.PagedResult<CurrencyRateDto>>("/api/sistema/cotizaciones?pageSize=50"))!;
		Assert.Contains(list.Items, r => r.Rate == 1000m && r.Source == "Manual");
		Assert.Contains(list.Items, r => r.Rate == 1234.5m && r.Source == "DolarApi");
	}

	[Fact]
	public async Task El_correo_guarda_la_contrasena_cifrada_y_envia_la_prueba()
	{
		var admin = await _api.AdminAsync();
		var save = await admin.PutAsJsonAsync("/api/sistema/correo", new MailSettingsDto
		{
			Provider = "Smtp", Host = "smtp.quorum.test", Port = 587, User = "quorum", Password = "secreto-smtp", FromAddress = "quorum@quorum.test", FromName = "Quorum",
		});
		Assert.Equal(HttpStatusCode.OK, save.StatusCode);
		var read = (await admin.GetFromJsonAsync<MailSettingsDto>("/api/sistema/correo"))!;
		Assert.True(read.HasPassword);
		Assert.Null(read.Password);
		var stored = await _api.WithDbAsync(db => Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.SingleAsync(db.Set<Quorum.Model.Sistema.MailSettings>()));
		Assert.NotEqual("secreto-smtp", stored.EncryptedPassword);

		var test = (await (await admin.PostAsJsonAsync("/api/sistema/correo/prueba", new SendTestMailRequest { To = "destino@quorum.test" })).Content.ReadFromJsonAsync<SendTestMailResponse>())!;
		Assert.True(test.Success, test.Error);
		Assert.Contains(_api.Mail.Sent, m => m.To.Any(t => t.Address == "destino@quorum.test"));
	}
}
