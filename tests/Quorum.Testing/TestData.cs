using Microsoft.EntityFrameworkCore;
using Quorum.Contracts.Seguridad;
using Quorum.Model.Personas;
using Quorum.Model.Proyectos;
using Quorum.Model.Seguridad;
using Quorum.Persistence.Context;
using Quorum.Services.Seguridad;

namespace Quorum.Testing;

/// <summary>
/// Datos de prueba directo en la base (sin pasar por la API): personas, equipos, proyectos con asignaciones y usuarios con roles. Cada
/// método guarda y devuelve la entidad. Los nombres llevan un sufijo aleatorio para no chocar entre pruebas de la misma base.
/// </summary>
public static class TestData
{
	public const string DefaultPassword = "Prueba2026x";

	public static string Unique(string prefix) => $"{prefix}-{Guid.NewGuid().ToString("N")[..8]}";

	public static async Task<JobRole> JobRoleAsync(QuorumDbContext db, string? name = null)
	{
		var role = new JobRole { Name = name ?? Unique("Rol") };
		db.Add(role);
		await db.SaveChangesAsync();
		return role;
	}

	public static async Task<Person> PersonAsync(QuorumDbContext db, string? firstName = null, Guid? managerId = null, DateOnly? hireDate = null, string? province = null)
	{
		var jobRole = await db.Set<JobRole>().FirstOrDefaultAsync() ?? await JobRoleAsync(db, "Desarrollador");
		var first = firstName ?? Unique("Persona");
		var person = new Person
		{
			FirstName = first,
			LastName = "Prueba",
			Email = $"{first.ToLowerInvariant()}@quorum.test",
			HireDate = hireDate ?? new DateOnly(2024, 1, 1),
			JobRoleId = jobRole.Id,
			ManagerId = managerId,
			Province = province,
		};
		db.Add(person);
		await db.SaveChangesAsync();
		return person;
	}

	public static async Task<Team> TeamAsync(QuorumDbContext db, Guid? leadPersonId, params Guid[] memberIds)
	{
		var team = new Team { Name = Unique("Equipo"), LeadPersonId = leadPersonId };
		foreach (var id in memberIds)
			team.Members.Add(new TeamMember { PersonId = id, From = new DateOnly(2024, 1, 1) });
		db.Add(team);
		await db.SaveChangesAsync();
		return team;
	}

	public static async Task<Project> ProjectAsync(QuorumDbContext db, Guid? managerPersonId = null, params Guid[] assignedPersonIds)
	{
		var project = new Project
		{
			Code = Unique("P").ToUpperInvariant(),
			Name = Unique("Proyecto"),
			ManagerPersonId = managerPersonId,
			StartDate = new DateOnly(2024, 1, 1),
			Status = ProjectStatus.Active,
		};
		foreach (var id in assignedPersonIds)
			project.Assignments.Add(new ProjectAssignment { PersonId = id, From = new DateOnly(2024, 1, 1), SoldAllocationPercent = 100, PlannedAllocationPercent = 100 });
		db.Add(project);
		await db.SaveChangesAsync();
		return project;
	}

	/// <summary>Usuario activo con los roles indicados (nombres de <see cref="QuorumPermissions.Roles"/>), sin cambio de contraseña pendiente.</summary>
	public static async Task<User> UserAsync(QuorumDbContext db, string? userName = null, Guid? personId = null, string password = DefaultPassword, params string[] roles)
	{
		var name = userName ?? Unique("usuario");
		var user = new User
		{
			UserName = name,
			DisplayName = name,
			Email = $"{name}@quorum.test",
			PasswordHash = PasswordHasher.Hash(password),
			PersonId = personId,
		};
		var roleIds = await db.Set<Role>().Where(r => roles.Contains(r.Name)).Select(r => r.Id).ToListAsync();
		if (roleIds.Count != roles.Length)
			throw new InvalidOperationException("Algún rol no existe: " + string.Join(", ", roles));
		foreach (var id in roleIds)
			user.UserRoles.Add(new UserRole { RoleId = id });
		db.Add(user);
		await db.SaveChangesAsync();
		return user;
	}

	/// <summary>Persona con usuario (y roles): el caso típico de un colaborador o gestor.</summary>
	public static async Task<(Person Person, User User)> PersonWithUserAsync(QuorumDbContext db, Guid? managerId = null, params string[] roles)
	{
		var person = await PersonAsync(db, managerId: managerId);
		var user = await UserAsync(db, personId: person.Id, roles: roles.Length == 0 ? [QuorumPermissions.Roles.Colaborador] : roles);
		return (person, user);
	}

	/// <summary>El admin del seed queda con <see cref="TestSettings.AdminPasswordChanged"/> y sin cambio obligatorio (idempotente).</summary>
	public static Task EnsureAdminPasswordChangedAsync(QuorumApiFactory api) => api.WithDbAsync(async db =>
	{
		var admin = await db.Set<User>().FirstAsync(u => u.UserName == TestSettings.AdminUserName);
		if (!admin.MustChangePassword && PasswordHasher.Verify(TestSettings.AdminPasswordChanged, admin.PasswordHash))
			return;
		admin.PasswordHash = PasswordHasher.Hash(TestSettings.AdminPasswordChanged);
		admin.MustChangePassword = false;
		admin.FailedLoginAttempts = 0;
		admin.LockoutEnd = null;
		await db.SaveChangesAsync();
	});
}
