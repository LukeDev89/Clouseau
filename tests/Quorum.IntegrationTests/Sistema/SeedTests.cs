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

	private static readonly string[] SeedActivityTypes = ["Desarrollo", "Reunión", "Soporte", "Capacitación", "Gestión"];
	private static readonly string[] SeedAbsenceTypes =
		["Vacaciones", "Enfermedad", "Examen", "Mudanza", "Casamiento", "Día de estudio", "Licencia sin goce"];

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
		// Other tests share the database and add their own types, holidays and channels: count only what the seed creates.
		Assert.Equal(SeedActivityTypes.Length, await db.Set<ActivityType>().CountAsync(a => SeedActivityTypes.Contains(a.Name)));
		Assert.True(await db.Set<ActivityType>().AnyAsync(a => a.Name == "Reunión" && a.RequiresComment));
		Assert.Equal(SeedAbsenceTypes.Length, await db.Set<AbsenceType>().CountAsync(a => SeedAbsenceTypes.Contains(a.Name)));
		var vacation = await db.Set<AbsenceType>().SingleAsync(a => a.Name == "Vacaciones");
		Assert.Equal(14, vacation.AnnualAllowanceDays);
		Assert.Equal(5, vacation.AllowanceStartsMonth);
		var sickness = await db.Set<AbsenceType>().SingleAsync(a => a.Name == "Enfermedad");
		Assert.True(sickness.RequiresAttachment);
		Assert.True(sickness.AllowPastDates);
		var holidayDates = DatabaseInitializer.ArgentinaHolidays.Select(h => h.Date).ToList();
		Assert.Equal(holidayDates.Count, await db.Set<Holiday>().CountAsync(h => h.Province == null && holidayDates.Contains(h.Date)));
		Assert.True(await db.Set<RagFactor>().CountAsync(f => f.Kind == RagFactorKind.Automatic) >= 5);
		Assert.True(await db.Set<RagFactor>().CountAsync(f => f.Kind == RagFactorKind.Manual) >= 3);
		Assert.Equal(1, await db.Set<Channel>().CountAsync(c => c.Kind == ChannelKind.General));
		Assert.Equal(1, await db.Set<Channel>().CountAsync(c => c.Kind == ChannelKind.Announcements));
	});

	[Fact]
	public async Task Volver_a_correr_la_semilla_no_duplica_nada()
	{
		await using (var scope = _api.Services.CreateAsyncScope())
			await scope.ServiceProvider.GetRequiredService<IDatabaseInitializer>().InitializeAsync();
		await _api.WithDbAsync(async db =>
		{
			Assert.Equal(5, await db.Set<Role>().CountAsync(r => r.IsSystem));
			Assert.Equal(SeedActivityTypes.Length, await db.Set<ActivityType>().CountAsync(a => SeedActivityTypes.Contains(a.Name)));
			Assert.Equal(SeedAbsenceTypes.Length, await db.Set<AbsenceType>().CountAsync(a => SeedAbsenceTypes.Contains(a.Name)));
			Assert.Equal(1, await db.Set<User>().CountAsync(u => u.UserName == Testing.TestSettings.AdminUserName));
			Assert.Equal(1, await db.Set<Channel>().CountAsync(c => c.Kind == ChannelKind.General));
			Assert.Equal(1, await db.Set<Channel>().CountAsync(c => c.Kind == ChannelKind.Announcements));
		});
	}
}
