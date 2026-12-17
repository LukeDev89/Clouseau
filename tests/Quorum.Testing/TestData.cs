using Microsoft.EntityFrameworkCore;
using Quorum.Contracts.Security;
using Quorum.Model.People;
using Quorum.Model.Projects;
using Quorum.Model.Security;
using Quorum.Persistence.Context;
using Quorum.Services.Security;

namespace Quorum.Testing;

/// <summary>
/// Test data written directly to the database (without going through the API): people, teams, projects with assignments and users with roles. Each
/// method saves and returns the entity. Names carry a random suffix so tests sharing the same database do not collide.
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

	/// <summary>Project owned by a team (its members see it; its lead manages it).</summary>
	public static async Task<Project> TeamProjectAsync(QuorumDbContext db, Guid teamId, Guid? managerPersonId = null)
	{
		var project = await ProjectAsync(db, managerPersonId);
		project.TeamId = teamId;
		await db.SaveChangesAsync();
		return project;
	}

	/// <summary>Active user with the given roles (names from <see cref="QuorumPermissions.Roles"/>), with no pending password change.</summary>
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
			throw new InvalidOperationException("Some role does not exist: " + string.Join(", ", roles));
		foreach (var id in roleIds)
			user.UserRoles.Add(new UserRole { RoleId = id });
		db.Add(user);
		await db.SaveChangesAsync();
		return user;
	}

	/// <summary>Person with a user (and roles): the typical case of a collaborator or manager.</summary>
	public static async Task<(Person Person, User User)> PersonWithUserAsync(QuorumDbContext db, Guid? managerId = null, params string[] roles)
	{
		var person = await PersonAsync(db, managerId: managerId);
		var user = await UserAsync(db, personId: person.Id, roles: roles.Length == 0 ? [QuorumPermissions.Roles.Collaborator] : roles);
		return (person, user);
	}

	/// <summary>Leaves the seed admin with <see cref="TestSettings.AdminPasswordChanged"/> and no required change (idempotent).</summary>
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
