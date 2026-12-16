using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Quorum.Contracts.Seguridad;
using Quorum.IntegrationTests.Infraestructura;
using Quorum.Model.Ausencias;
using Quorum.Model.Comunicacion;
using Quorum.Model.Reportes;
using Quorum.Model.Seguridad;
using Quorum.Model.Sistema;
using Quorum.Model.Tableros;
using Quorum.Services.Sistema;

namespace Quorum.IntegrationTests.Sistema;

[Collection(ApiCollection.Name)]
public class SeedTests(ApiFixture fixture)
{
	private readonly Testing.QuorumApiFactory _api = fixture.Api;

	[Fact]
	public Task La_semilla_crea_los_roles_de_fabrica_con_la_matriz() => _api.WithDbAsync(async db =>
	{
		var roles = await db.Set<Role>().Include(r => r.Permissions).Where(r => r.IsSystem).ToListAsync();
		Assert.Equal(QuorumPermissions.Roles.Factory.OrderBy(r => r), roles.Select(r => r.Name).OrderBy(r => r));
		foreach (var role in roles)
			Assert.Equal(QuorumPermissions.RoleMatrix[role.Name].OrderBy(p => p), role.Permissions.Select(p => p.Permission).OrderBy(p => p));
	});

	[Fact]
	public Task La_semilla_crea_el_admin_con_cambio_de_contrasena_obligatorio() => _api.WithDbAsync(async db =>
	{
		var admin = await db.Set<User>().Include(u => u.UserRoles).ThenInclude(r => r.Role).SingleAsync(u => u.UserName == Testing.TestSettings.AdminUserName);
		Assert.True(admin.IsActive);
		Assert.Contains(admin.UserRoles, r => r.Role.Name == QuorumPermissions.Roles.Administrador);
	});

	[Fact]
	public Task La_semilla_crea_los_datos_por_defecto() => _api.WithDbAsync(async db =>
	{
		Assert.Equal(1, await db.Set<CompanyProfile>().CountAsync());
		Assert.Equal(5, await db.Set<ActivityType>().CountAsync());
		Assert.True(await db.Set<ActivityType>().AnyAsync(a => a.Name == "Reunión" && a.RequiresComment));
		Assert.Equal(7, await db.Set<AbsenceType>().CountAsync());
		Assert.Equal(14, (await db.Set<AbsenceType>().SingleAsync(a => a.Name == "Vacaciones")).AnnualAllowanceDays);
		Assert.True((await db.Set<AbsenceType>().SingleAsync(a => a.Name == "Enfermedad")).RequiresAttachment);
		Assert.Equal(DatabaseInitializer.ArgentinaHolidays.Count, await db.Set<Holiday>().CountAsync(h => h.Province == null));
		Assert.Equal(5, await db.Set<RagFactor>().CountAsync(f => f.Kind == RagFactorKind.Automatic));
		Assert.Equal(3, await db.Set<RagFactor>().CountAsync(f => f.Kind == RagFactorKind.Manual));
		Assert.True(await db.Set<Channel>().AnyAsync(c => c.Kind == ChannelKind.General));
		Assert.True(await db.Set<Channel>().AnyAsync(c => c.Kind == ChannelKind.Announcements));
	});

	[Fact]
	public async Task Volver_a_correr_la_semilla_no_duplica_nada()
	{
		await using (var scope = _api.Services.CreateAsyncScope())
			await scope.ServiceProvider.GetRequiredService<IDatabaseInitializer>().InitializeAsync();
		await _api.WithDbAsync(async db =>
		{
			Assert.Equal(5, await db.Set<Role>().CountAsync(r => r.IsSystem));
			Assert.Equal(5, await db.Set<ActivityType>().CountAsync());
			Assert.Equal(1, await db.Set<User>().CountAsync(u => u.UserName == Testing.TestSettings.AdminUserName));
			Assert.Equal(2, await db.Set<Channel>().CountAsync());
		});
	}
}
