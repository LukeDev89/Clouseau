using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Quorum.Contracts.Common;
using Quorum.Contracts.Security;
using Quorum.IntegrationTests.Infrastructure;
using Quorum.Model.Settings;
using Quorum.Testing;

namespace Quorum.IntegrationTests.Security;

[Collection(ApiCollection.Name)]
public class UsersTests(ApiFixture fixture)
{
	private readonly QuorumApiFactory _api = fixture.Api;

	private async Task<Guid> RoleAsync(HttpClient admin, string name) =>
		(await admin.GetFromJsonAsync<List<RoleDto>>("/api/system/roles"))!.Single(r => r.Name == name).Id;

	[Fact]
	public async Task Admin_creates_a_user_who_logs_in_and_must_change_the_password()
	{
		var admin = await _api.AdminAsync();
		var userName = TestData.Unique("alta");
		var create = await admin.PostAsJsonAsync("/api/system/users", new SaveUserRequest
		{
			UserName = userName,
			DisplayName = "Alta Prueba",
			Email = $"{userName}@quorum.test",
			RoleIds = [await RoleAsync(admin, QuorumPermissions.Roles.HumanResources)],
			InitialPassword = "Inicial2026x",
		});
		Assert.Equal(HttpStatusCode.Created, create.StatusCode);
		var created = (await create.Content.ReadFromJsonAsync<CreateUserResponse>())!;
		Assert.True(created.User.MustChangePassword);
		Assert.Null(created.GeneratedPassword);

		var (_, login) = await _api.LoginAsync(userName, "Inicial2026x");
		Assert.True(login.User.MustChangePassword);
		Assert.Contains(QuorumPermissions.Absences.Approve, login.User.Permissions);

		var list = (await admin.GetFromJsonAsync<PagedResult<UserListItemDto>>($"/api/system/users?search={userName}"))!;
		Assert.Equal(1, list.Total);
		Assert.Equal([QuorumPermissions.Roles.HumanResources], list.Items[0].Roles);
	}

	[Fact]
	public async Task Generated_password_goes_by_mail_when_the_user_has_an_email_and_there_is_a_mail_server()
	{
		var admin = await _api.AdminAsync();
		var person = await _api.WithDbAsync(db => TestData.PersonAsync(db));
		var userName = TestData.Unique("conmail");
		var email = $"{userName}@quorum.test";
		var create = await admin.PostAsJsonAsync("/api/system/users", new SaveUserRequest
		{
			UserName = userName,
			DisplayName = "Con Correo",
			Email = email,
			PersonId = person.Id,
			RoleIds = [await RoleAsync(admin, QuorumPermissions.Roles.Collaborator)],
		});
		Assert.Equal(HttpStatusCode.Created, create.StatusCode);
		var created = (await create.Content.ReadFromJsonAsync<CreateUserResponse>())!;
		Assert.True(created.EmailQueued);
		Assert.Null(created.GeneratedPassword);
		Assert.Equal(person.Id, created.User.PersonId);
		var mail = await _api.WithDbAsync(db => db.Set<MailOutbox>().AsNoTracking().SingleAsync(m => m.To == email));
		Assert.Equal("users.welcome", mail.Category);
	}

	[Fact]
	public async Task Generated_password_comes_back_when_the_user_has_no_email()
	{
		var admin = await _api.AdminAsync();
		var userName = TestData.Unique("sinmail");
		var created = await CreateGeneratedAsync(admin, userName, email: null);
		Assert.False(created.EmailQueued);
		Assert.False(string.IsNullOrWhiteSpace(created.GeneratedPassword));

		var (_, login) = await _api.LoginAsync(userName, created.GeneratedPassword!);
		Assert.True(login.User.MustChangePassword);
	}

	[Fact]
	public async Task Generated_password_comes_back_when_there_is_no_mail_server()
	{
		var admin = await _api.AdminAsync();
		var userName = TestData.Unique("sinserver");
		var email = $"{userName}@quorum.test";
		_api.Mail.Configured = false;
		try
		{
			var created = await CreateGeneratedAsync(admin, userName, email);
			Assert.False(created.EmailQueued);
			Assert.False(string.IsNullOrWhiteSpace(created.GeneratedPassword));
			Assert.False(await _api.WithDbAsync(db => db.Set<MailOutbox>().AnyAsync(m => m.To == email)));
			var (_, login) = await _api.LoginAsync(userName, created.GeneratedPassword!);
			Assert.True(login.User.MustChangePassword);

			var reset = await admin.PostAsJsonAsync($"/api/system/users/{created.User.Id}/reset-password", new ResetUserPasswordRequest());
			var response = (await reset.Content.ReadFromJsonAsync<ResetUserPasswordResponse>())!;
			Assert.False(response.EmailQueued);
			Assert.False(string.IsNullOrWhiteSpace(response.GeneratedPassword));
		}
		finally
		{
			_api.Mail.Configured = true;
		}
	}

	private async Task<CreateUserResponse> CreateGeneratedAsync(HttpClient admin, string userName, string? email)
	{
		var create = await admin.PostAsJsonAsync("/api/system/users", new SaveUserRequest
		{
			UserName = userName,
			DisplayName = "Sin Correo",
			Email = email,
			RoleIds = [await RoleAsync(admin, QuorumPermissions.Roles.Collaborator)],
		});
		Assert.Equal(HttpStatusCode.Created, create.StatusCode);
		return (await create.Content.ReadFromJsonAsync<CreateUserResponse>())!;
	}

	[Fact]
	public async Task User_name_cannot_be_repeated()
	{
		var admin = await _api.AdminAsync();
		var existing = await _api.WithDbAsync(db => TestData.UserAsync(db));
		var response = await admin.PostAsJsonAsync("/api/system/users", new SaveUserRequest { UserName = existing.UserName.ToUpperInvariant(), DisplayName = "Otro" });
		await Problems.AssertProblemAsync(response, HttpStatusCode.Conflict, "users.duplicateName");
	}

	[Fact]
	public async Task Invalid_create_returns_400_with_field_errors()
	{
		var admin = await _api.AdminAsync();
		var response = await admin.PostAsJsonAsync("/api/system/users", new SaveUserRequest { UserName = "", DisplayName = "", Email = "no-es-correo" });
		var (status, code, body) = await Problems.ReadAsync(response);
		Assert.Equal(HttpStatusCode.BadRequest, status);
		Assert.Equal("general.validation", code);
		Assert.True(body.GetProperty("errors").EnumerateObject().Any());
	}

	[Fact]
	public async Task Changing_roles_closes_the_user_sessions()
	{
		var admin = await _api.AdminAsync();
		var user = await _api.WithDbAsync(db => TestData.UserAsync(db, roles: QuorumPermissions.Roles.Collaborator));
		var (client, _) = await _api.LoginAsync(user.UserName, TestData.DefaultPassword);

		var update = await admin.PutAsJsonAsync($"/api/system/users/{user.Id}", new SaveUserRequest
		{
			UserName = user.UserName,
			DisplayName = user.DisplayName,
			Email = user.Email,
			IsActive = true,
			RoleIds = [await RoleAsync(admin, QuorumPermissions.Roles.Finance)],
		});
		Assert.Equal(HttpStatusCode.OK, update.StatusCode);
		Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);

		var (_, login) = await _api.LoginAsync(user.UserName, TestData.DefaultPassword);
		Assert.Contains(QuorumPermissions.Reports.Profitability, login.User.Permissions);
	}

	[Fact]
	public async Task Deactivating_a_user_prevents_login()
	{
		var admin = await _api.AdminAsync();
		var user = await _api.WithDbAsync(db => TestData.UserAsync(db));
		var update = await admin.PutAsJsonAsync($"/api/system/users/{user.Id}", new SaveUserRequest
		{
			UserName = user.UserName,
			DisplayName = user.DisplayName,
			IsActive = false,
			RoleIds = [await RoleAsync(admin, QuorumPermissions.Roles.Collaborator)],
		});
		Assert.Equal(HttpStatusCode.OK, update.StatusCode);
		var login = await _api.Anonymous().PostAsJsonAsync("/api/auth/login", new LoginRequest { UserName = user.UserName, Password = TestData.DefaultPassword, MachineId = TestSettings.MachineId });
		Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
	}

	[Fact]
	public async Task Factory_roles_are_read_only_and_custom_ones_are_editable()
	{
		var admin = await _api.AdminAsync();
		var rrhh = await RoleAsync(admin, QuorumPermissions.Roles.HumanResources);
		var edit = await admin.PutAsJsonAsync($"/api/system/roles/{rrhh}", new SaveRoleRequest { Name = "HumanResources", Permissions = [QuorumPermissions.TimeTracking.Log] });
		await Problems.AssertProblemAsync(edit, HttpStatusCode.Conflict, "roles.factoryRole");

		var name = TestData.Unique("Auditor");
		var create = await admin.PostAsJsonAsync("/api/system/roles", new SaveRoleRequest { Name = name, Permissions = [QuorumPermissions.System.Audit] });
		Assert.Equal(HttpStatusCode.OK, create.StatusCode);
		var role = (await create.Content.ReadFromJsonAsync<RoleDto>())!;
		Assert.False(role.IsSystem);

		var invalid = await admin.PostAsJsonAsync("/api/system/roles", new SaveRoleRequest { Name = TestData.Unique("Malo"), Permissions = ["TimeTracking.Invented"] });
		Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

		Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/system/roles/{role.Id}")).StatusCode);
	}

	[Fact]
	public async Task Actions_are_audited()
	{
		var admin = await _api.AdminAsync();
		var page = (await admin.GetFromJsonAsync<PagedResult<Quorum.Contracts.Settings.AuditLogDto>>("/api/system/audit?pageSize=50"))!;
		Assert.Contains(page.Items, a => a.Action.StartsWith("auth.", StringComparison.Ordinal) || a.Action.StartsWith("login", StringComparison.OrdinalIgnoreCase));
	}
}
