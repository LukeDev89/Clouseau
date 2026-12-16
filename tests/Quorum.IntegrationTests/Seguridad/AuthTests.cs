using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Quorum.Contracts.Seguridad;
using Quorum.IntegrationTests.Infraestructura;
using Quorum.Model.Seguridad;
using Quorum.Services.Sistema;
using Quorum.Testing;

namespace Quorum.IntegrationTests.Seguridad;

[Collection(ApiCollection.Name)]
public partial class AuthTests(ApiFixture fixture)
{
	private readonly QuorumApiFactory _api = fixture.Api;

	private static LoginRequest Login(string user, string password, bool remember = false) =>
		new() { UserName = user, Password = password, RememberMe = remember, MachineId = TestSettings.MachineId };

	[Fact]
	public async Task El_login_devuelve_tokens_permisos_y_el_usuario()
	{
		var user = await _api.WithDbAsync(db => TestData.UserAsync(db, roles: QuorumPermissions.Roles.GestorDeProyectos));
		var response = await _api.Anonymous().PostAsJsonAsync("/api/auth/login", Login(user.UserName.ToUpperInvariant(), TestData.DefaultPassword));
		Assert.Equal(HttpStatusCode.OK, response.StatusCode);
		var login = (await response.Content.ReadFromJsonAsync<LoginResponse>())!;
		Assert.False(string.IsNullOrEmpty(login.AccessToken));
		Assert.False(string.IsNullOrEmpty(login.RefreshToken));
		Assert.Equal(user.Id, login.User.Id);
		Assert.Contains(QuorumPermissions.Horas.Aprobar, login.User.Permissions);
		Assert.Contains(QuorumPermissions.Roles.GestorDeProyectos, login.User.Roles);
		Assert.False(login.User.MustChangePassword);
	}

	[Fact]
	public async Task Una_contrasena_incorrecta_responde_401_con_los_intentos_restantes()
	{
		var user = await _api.WithDbAsync(db => TestData.UserAsync(db));
		var response = await _api.Anonymous().PostAsJsonAsync("/api/auth/login", Login(user.UserName, "otra-cosa-1"));
		var (status, code, body) = await Problemas.LeerAsync(response);
		Assert.Equal(HttpStatusCode.Unauthorized, status);
		Assert.Equal("auth.credencialesInvalidasConIntentos", code);
		Assert.Equal("4", body.GetProperty("args")[0].GetString());
	}

	[Fact]
	public async Task Un_usuario_inexistente_responde_lo_mismo_sin_revelar_nada()
	{
		var response = await _api.Anonymous().PostAsJsonAsync("/api/auth/login", Login("no-existe", "algo12345"));
		await Problemas.AssertProblemaAsync(response, HttpStatusCode.Unauthorized, "auth.credencialesInvalidas");
	}

	[Fact]
	public async Task Cinco_intentos_fallidos_bloquean_y_el_bloqueo_vence()
	{
		var user = await _api.WithDbAsync(db => TestData.UserAsync(db));
		var client = _api.Anonymous();
		for (var i = 0; i < 4; i++)
			await client.PostAsJsonAsync("/api/auth/login", Login(user.UserName, "mala12345"));
		await Problemas.AssertProblemaAsync(await client.PostAsJsonAsync("/api/auth/login", Login(user.UserName, "mala12345")), HttpStatusCode.Unauthorized, "auth.bloqueado");

		// Bloqueado: ni con la contraseña correcta.
		await Problemas.AssertProblemaAsync(await client.PostAsJsonAsync("/api/auth/login", Login(user.UserName, TestData.DefaultPassword)), HttpStatusCode.Unauthorized, "auth.bloqueado");

		// El JWT lo valida el reloj real: el reloj de la prueba vuelve atrás para no afectar a las demás.
		_api.Clock.Advance(TimeSpan.FromMinutes(16));
		try
		{
			var ok = await client.PostAsJsonAsync("/api/auth/login", Login(user.UserName, TestData.DefaultPassword));
			Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
		}
		finally
		{
			_api.Clock.Advance(TimeSpan.FromMinutes(-16));
		}
	}

	[Fact]
	public async Task El_refresh_rota_el_token_y_el_reuso_cierra_la_sesion()
	{
		var user = await _api.WithDbAsync(db => TestData.UserAsync(db));
		var (_, login) = await _api.LoginAsync(user.UserName, TestData.DefaultPassword, rememberMe: true);
		var client = _api.Anonymous();

		var refreshed = await client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest { RefreshToken = login.RefreshToken, MachineId = TestSettings.MachineId });
		Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
		var second = (await refreshed.Content.ReadFromJsonAsync<LoginResponse>())!;
		Assert.NotEqual(login.RefreshToken, second.RefreshToken);

		// El token viejo vuelve a aparecer: se revoca la sesión entera.
		var reuse = await client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest { RefreshToken = login.RefreshToken, MachineId = TestSettings.MachineId });
		Assert.Equal(HttpStatusCode.Unauthorized, reuse.StatusCode);
		var afterReuse = await client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest { RefreshToken = second.RefreshToken, MachineId = TestSettings.MachineId });
		Assert.Equal(HttpStatusCode.Unauthorized, afterReuse.StatusCode);

		// Y el JWT de esa sesión deja de valer.
		var withJwt = _api.Anonymous();
		withJwt.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", second.AccessToken);
		Assert.Equal(HttpStatusCode.Unauthorized, (await withJwt.GetAsync("/api/auth/me")).StatusCode);
	}

	[Fact]
	public async Task Cerrar_sesion_revoca_el_jwt_y_el_refresh()
	{
		var user = await _api.WithDbAsync(db => TestData.UserAsync(db));
		var (client, login) = await _api.LoginAsync(user.UserName, TestData.DefaultPassword);
		Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/me")).StatusCode);

		var logout = await client.PostAsJsonAsync("/api/auth/logout", new LogoutRequest { RefreshToken = login.RefreshToken });
		Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
		Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
		var refresh = await _api.Anonymous().PostAsJsonAsync("/api/auth/refresh", new RefreshRequest { RefreshToken = login.RefreshToken, MachineId = TestSettings.MachineId });
		Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
	}

	[Fact]
	public async Task Sin_token_la_api_responde_401_y_sin_permiso_403()
	{
		Assert.Equal(HttpStatusCode.Unauthorized, (await _api.Anonymous().GetAsync("/api/sistema/usuarios")).StatusCode);

		var user = await _api.WithDbAsync(db => TestData.UserAsync(db, roles: QuorumPermissions.Roles.Colaborador));
		var (client, _) = await _api.LoginAsync(user.UserName, TestData.DefaultPassword);
		Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/sistema/usuarios")).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/sistema/auditoria")).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync("/api/sistema/empresa", new { name = "X" })).StatusCode);
		// Lo que cualquier usuario puede leer.
		Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/sistema/empresa")).StatusCode);
		Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/notificaciones/resumen")).StatusCode);
	}

	[Fact]
	public async Task Con_contrasena_inicial_solo_puede_cambiarla()
	{
		var userName = TestData.Unique("nuevo");
		await _api.WithDbAsync(async db =>
		{
			var u = await TestData.UserAsync(db, userName, roles: QuorumPermissions.Roles.Administrador);
			u.MustChangePassword = true;
			await db.SaveChangesAsync();
		});
		var (client, login) = await _api.LoginAsync(userName, TestData.DefaultPassword);
		Assert.True(login.User.MustChangePassword);
		await Problemas.AssertProblemaAsync(await client.GetAsync("/api/sistema/usuarios"), HttpStatusCode.Forbidden, "auth.debeCambiarContrasena");

		var change = await client.PostAsJsonAsync("/api/auth/change-password", new ChangePasswordRequest { CurrentPassword = TestData.DefaultPassword, NewPassword = "Nueva2026clave" });
		Assert.Equal(HttpStatusCode.NoContent, change.StatusCode);

		// El refresh entrega un JWT sin la marca y la API ya responde.
		var refreshed = await _api.Anonymous().PostAsJsonAsync("/api/auth/refresh", new RefreshRequest { RefreshToken = login.RefreshToken, MachineId = TestSettings.MachineId });
		var renewed = (await refreshed.Content.ReadFromJsonAsync<LoginResponse>())!;
		Assert.False(renewed.User.MustChangePassword);
		client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", renewed.AccessToken);
		Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/sistema/usuarios")).StatusCode);
	}

	[Fact]
	public async Task Una_contrasena_nueva_debil_se_rechaza_con_400()
	{
		var user = await _api.WithDbAsync(db => TestData.UserAsync(db));
		var (client, _) = await _api.LoginAsync(user.UserName, TestData.DefaultPassword);
		var response = await client.PostAsJsonAsync("/api/auth/change-password", new ChangePasswordRequest { CurrentPassword = TestData.DefaultPassword, NewPassword = "corta" });
		await Problemas.AssertProblemaAsync(response, HttpStatusCode.BadRequest, "auth.contrasenaDebil");
	}

	[Fact]
	public async Task Recuperar_la_contrasena_por_correo_y_restablecerla()
	{
		var user = await _api.WithDbAsync(db => TestData.UserAsync(db));
		var forgot = await _api.Anonymous().PostAsJsonAsync("/api/auth/forgot-password", new ForgotPasswordRequest { UserNameOrEmail = user.Email! });
		Assert.Equal(HttpStatusCode.NoContent, forgot.StatusCode);

		// Un usuario inexistente responde igual.
		Assert.Equal(HttpStatusCode.NoContent, (await _api.Anonymous().PostAsJsonAsync("/api/auth/forgot-password", new ForgotPasswordRequest { UserNameOrEmail = "nadie@x.test" })).StatusCode);

		await using (var scope = _api.Services.CreateAsyncScope())
			await scope.ServiceProvider.GetRequiredService<IMailOutboxProcessor>().ProcessPendingAsync();
		var mail = _api.Mail.Sent.Last(m => m.To.Any(t => t.Address == user.Email));
		var token = TokenRegex().Match(mail.HtmlBody ?? string.Empty).Groups[1].Value;
		Assert.False(string.IsNullOrEmpty(token));

		var reset = await _api.Anonymous().PostAsJsonAsync("/api/auth/reset-password", new ResetPasswordRequest { Token = WebUtility.UrlDecode(token), NewPassword = "Restablecida2026" });
		Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
		var (_, login) = await _api.LoginAsync(user.UserName, "Restablecida2026");
		Assert.Equal(user.Id, login.User.Id);

		// El enlace sirve una sola vez.
		var again = await _api.Anonymous().PostAsJsonAsync("/api/auth/reset-password", new ResetPasswordRequest { Token = WebUtility.UrlDecode(token), NewPassword = "OtraVez2026x" });
		await Problemas.AssertProblemaAsync(again, HttpStatusCode.BadRequest, "auth.tokenRecuperacionInvalido");
	}

	[Fact]
	public async Task Las_sesiones_propias_se_listan_y_se_cierran()
	{
		var user = await _api.WithDbAsync(db => TestData.UserAsync(db));
		var (client, _) = await _api.LoginAsync(user.UserName, TestData.DefaultPassword);
		var (other, _) = await _api.LoginAsync(user.UserName, TestData.DefaultPassword);
		var sessions = (await client.GetFromJsonAsync<List<SessionDto>>("/api/auth/sessions"))!;
		Assert.Equal(2, sessions.Count);
		var otherSession = sessions.Single(s => !s.IsCurrent);
		Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/auth/sessions/{otherSession.Id}")).StatusCode);
		Assert.Equal(HttpStatusCode.Unauthorized, (await other.GetAsync("/api/auth/me")).StatusCode);
		Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/me")).StatusCode);
	}

	[GeneratedRegex("token=([^\"&<\\s]+)")]
	private static partial Regex TokenRegex();
}
