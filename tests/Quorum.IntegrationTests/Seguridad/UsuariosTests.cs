using System.Net;
using System.Net.Http.Json;
using Quorum.Contracts.Comun;
using Quorum.Contracts.Seguridad;
using Quorum.IntegrationTests.Infraestructura;
using Quorum.Testing;

namespace Quorum.IntegrationTests.Seguridad;

[Collection(ApiCollection.Name)]
public class UsuariosTests(ApiFixture fixture)
{
	private readonly QuorumApiFactory _api = fixture.Api;

	private async Task<Guid> RolAsync(HttpClient admin, string nombre) =>
		(await admin.GetFromJsonAsync<List<RoleDto>>("/api/sistema/roles"))!.Single(r => r.Name == nombre).Id;

	[Fact]
	public async Task El_admin_crea_un_usuario_que_entra_y_debe_cambiar_la_contrasena()
	{
		var admin = await _api.AdminAsync();
		var userName = TestData.Unique("alta");
		var create = await admin.PostAsJsonAsync("/api/sistema/usuarios", new SaveUserRequest
		{
			UserName = userName,
			DisplayName = "Alta Prueba",
			Email = $"{userName}@quorum.test",
			RoleIds = [await RolAsync(admin, QuorumPermissions.Roles.Rrhh)],
			InitialPassword = "Inicial2026x",
		});
		Assert.Equal(HttpStatusCode.Created, create.StatusCode);
		var created = (await create.Content.ReadFromJsonAsync<UserDto>())!;
		Assert.True(created.MustChangePassword);

		var (_, login) = await _api.LoginAsync(userName, "Inicial2026x");
		Assert.True(login.User.MustChangePassword);
		Assert.Contains(QuorumPermissions.Ausencias.Aprobar, login.User.Permissions);

		var list = (await admin.GetFromJsonAsync<PagedResult<UserListItemDto>>($"/api/sistema/usuarios?search={userName}"))!;
		Assert.Equal(1, list.Total);
		Assert.Equal([QuorumPermissions.Roles.Rrhh], list.Items[0].Roles);
	}

	[Fact]
	public async Task No_se_puede_repetir_el_nombre_de_usuario()
	{
		var admin = await _api.AdminAsync();
		var existing = await _api.WithDbAsync(db => TestData.UserAsync(db));
		var response = await admin.PostAsJsonAsync("/api/sistema/usuarios", new SaveUserRequest { UserName = existing.UserName.ToUpperInvariant(), DisplayName = "Otro" });
		await Problemas.AssertProblemaAsync(response, HttpStatusCode.Conflict, "usuarios.nombreDuplicado");
	}

	[Fact]
	public async Task Un_alta_invalida_devuelve_400_con_los_errores_por_campo()
	{
		var admin = await _api.AdminAsync();
		var response = await admin.PostAsJsonAsync("/api/sistema/usuarios", new SaveUserRequest { UserName = "", DisplayName = "", Email = "no-es-correo" });
		var (status, code, body) = await Problemas.LeerAsync(response);
		Assert.Equal(HttpStatusCode.BadRequest, status);
		Assert.Equal("general.validacion", code);
		Assert.True(body.GetProperty("errors").EnumerateObject().Any());
	}

	[Fact]
	public async Task Cambiar_los_roles_cierra_las_sesiones_del_usuario()
	{
		var admin = await _api.AdminAsync();
		var user = await _api.WithDbAsync(db => TestData.UserAsync(db, roles: QuorumPermissions.Roles.Colaborador));
		var (client, _) = await _api.LoginAsync(user.UserName, TestData.DefaultPassword);

		var update = await admin.PutAsJsonAsync($"/api/sistema/usuarios/{user.Id}", new SaveUserRequest
		{
			UserName = user.UserName,
			DisplayName = user.DisplayName,
			Email = user.Email,
			IsActive = true,
			RoleIds = [await RolAsync(admin, QuorumPermissions.Roles.Finanzas)],
		});
		Assert.Equal(HttpStatusCode.OK, update.StatusCode);
		Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);

		var (_, login) = await _api.LoginAsync(user.UserName, TestData.DefaultPassword);
		Assert.Contains(QuorumPermissions.Reportes.Rentabilidad, login.User.Permissions);
	}

	[Fact]
	public async Task Desactivar_un_usuario_le_impide_entrar()
	{
		var admin = await _api.AdminAsync();
		var user = await _api.WithDbAsync(db => TestData.UserAsync(db));
		var update = await admin.PutAsJsonAsync($"/api/sistema/usuarios/{user.Id}", new SaveUserRequest
		{
			UserName = user.UserName,
			DisplayName = user.DisplayName,
			IsActive = false,
			RoleIds = [await RolAsync(admin, QuorumPermissions.Roles.Colaborador)],
		});
		Assert.Equal(HttpStatusCode.OK, update.StatusCode);
		var login = await _api.Anonymous().PostAsJsonAsync("/api/auth/login", new LoginRequest { UserName = user.UserName, Password = TestData.DefaultPassword, MachineId = TestSettings.MachineId });
		Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
	}

	[Fact]
	public async Task Los_roles_de_fabrica_no_se_modifican_y_los_propios_si()
	{
		var admin = await _api.AdminAsync();
		var rrhh = await RolAsync(admin, QuorumPermissions.Roles.Rrhh);
		var edit = await admin.PutAsJsonAsync($"/api/sistema/roles/{rrhh}", new SaveRoleRequest { Name = "RRHH", Permissions = [QuorumPermissions.Horas.Cargar] });
		await Problemas.AssertProblemaAsync(edit, HttpStatusCode.Conflict, "roles.rolDeFabrica");

		var nombre = TestData.Unique("Auditor");
		var create = await admin.PostAsJsonAsync("/api/sistema/roles", new SaveRoleRequest { Name = nombre, Permissions = [QuorumPermissions.Sistema.Auditoria] });
		Assert.Equal(HttpStatusCode.OK, create.StatusCode);
		var role = (await create.Content.ReadFromJsonAsync<RoleDto>())!;
		Assert.False(role.IsSystem);

		var invalid = await admin.PostAsJsonAsync("/api/sistema/roles", new SaveRoleRequest { Name = TestData.Unique("Malo"), Permissions = ["Horas.Inventar"] });
		Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

		Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/sistema/roles/{role.Id}")).StatusCode);
	}

	[Fact]
	public async Task Las_acciones_quedan_en_la_auditoria()
	{
		var admin = await _api.AdminAsync();
		var page = (await admin.GetFromJsonAsync<PagedResult<Quorum.Contracts.Sistema.AuditLogDto>>("/api/sistema/auditoria?pageSize=50"))!;
		Assert.Contains(page.Items, a => a.Action.StartsWith("auth.", StringComparison.Ordinal) || a.Action.StartsWith("login", StringComparison.OrdinalIgnoreCase));
	}
}
