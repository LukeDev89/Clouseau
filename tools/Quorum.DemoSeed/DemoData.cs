using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Quorum.Contracts.Errors;
using Quorum.Contracts.Security;
using Quorum.Model.Absences;
using Quorum.Model.Boards;
using Quorum.Model.Clients;
using Quorum.Model.Communication;
using Quorum.Model.Feedback;
using Quorum.Model.Incidents;
using Quorum.Model.Inventory;
using Quorum.Model.People;
using Quorum.Model.Projects;
using Quorum.Model.Reports;
using Quorum.Model.Security;
using Quorum.Model.Settings;
using Quorum.Model.TimeTracking;
using Quorum.Persistence.Context;
using Quorum.Services.Security;

namespace Quorum.DemoSeed;

/// <summary>
/// Realistic company written straight to the database: people (all of them with a user and the same development password) with roles and
/// costs, teams, clients with contracts, projects with assignments and tasks, about three months of hours up to today (working days, without
/// holidays or approved absences; old weeks approved and their months closed, last week submitted or rejected, the current one in draft),
/// absences, wall posts with comments, weekly RAG reports, feedback, HR incidents, inventory, overhead costs and notifications. Dates are
/// relative to <c>today</c>. Used by the Quorum.DemoSeed tool (development database) and by the visual audit of Quorum.UiE2E.
/// It only adds: it never updates or deletes existing rows, and names that must be unique get a suffix when they are already taken.
/// </summary>
public static class DemoData
{
	public const string AdminUser = "laura.gomez";
	public const string CollaboratorUser = "martin.perez";

	/// <summary>Password of every seeded user (development only). Meets PasswordPolicy: letters, digits and 8 or more characters.</summary>
#pragma warning disable S2068 // Known on purpose: demo users of the development database (documented in the tool README).
	public const string Password = "Quorum.2026";
#pragma warning restore S2068

	/// <summary>SystemSettings key written when the demo data is seeded (its value is the date and time).</summary>
	public const string MarkerKey = "DemoSeed.SeededAt";

	/// <summary>Full weeks of hours before the current one.</summary>
	public const int WeeksOfHours = 13;

	public sealed record DemoUser(string UserName, string FullName, string Role);

	public sealed record Ids(Guid ProjectId, Guid ClientId, Guid PersonId, Guid AssetId, Guid ReviewId, Guid BoardConnectionId, IReadOnlyList<DemoUser> Users);

	/// <summary>True when the demo data is already there (the marker or the <see cref="AdminUser"/> user).</summary>
	public static async Task<bool> IsSeededAsync(QuorumDbContext db, CancellationToken cancellationToken = default) =>
		await db.Set<SystemSetting>().AnyAsync(s => s.Key == MarkerKey, cancellationToken)
		|| await db.Set<User>().AnyAsync(u => u.UserName.ToLower() == AdminUser, cancellationToken);

	public static async Task<Ids> SeedAsync(QuorumDbContext db, DateOnly today, CancellationToken cancellationToken = default)
	{
		var now = DateTimeOffset.UtcNow;
		var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
		var firstMonday = monday.AddDays(-7 * WeeksOfHours);
		// Contracts, projects, assignments and costs start well before the first week of hours.
		var since = new DateOnly(firstMonday.Year, firstMonday.Month, 1).AddMonths(-3);
		var currentMonth = new DateOnly(today.Year, today.Month, 1);

		DateTimeOffset At(DateOnly date, int hour)
		{
			var instant = new DateTimeOffset(date.ToDateTime(new TimeOnly(hour, 0)), TimeSpan.FromHours(-3)).ToUniversalTime();
			return instant > now ? now : instant;
		}

		// Catalogs: the existing ones are reused by name.
		string[] roleNames = ["Desarrollador", "Analista funcional", "QA", "Líder técnico", "Diseñadora UX", "Gerente de proyecto"];
		string[] roleColors = ["#2563eb", "#8b5cf6", "#10B981", "#F59E0B", "#ec4899", "#0288d1"];
		var existingRoles = await db.Set<JobRole>().ToListAsync(cancellationToken);
		var jobRoles = roleNames.Select((n, i) => existingRoles.FirstOrDefault(r => r.Name == n) ?? Added(db, new JobRole { Name = n, Hierarchy = i, Color = roleColors[i] })).ToList();
		var existingSeniorities = await db.Set<Seniority>().ToListAsync(cancellationToken);
		var seniorities = new[] { "Junior", "Semi Senior", "Senior" }
			.Select((n, i) => existingSeniorities.FirstOrDefault(s => s.Name == n) ?? Added(db, new Seniority { Name = n, Order = i })).ToList();

		(string First, string Last, int Role, int Sen, string Province)[] rows =
		[
			("Laura", "Gómez", 5, 2, "Buenos Aires"),
			("Martín", "Pérez", 0, 1, "Córdoba"),
			("Sofía", "Fernández", 3, 2, "Ciudad Autónoma de Buenos Aires"),
			("Julián", "Rodríguez", 0, 2, "Santa Fe"),
			("Valentina", "López", 1, 1, "Mendoza"),
			("Tomás", "Martínez", 2, 0, "Buenos Aires"),
			("Camila", "Sánchez", 4, 1, "Ciudad Autónoma de Buenos Aires"),
			("Nicolás", "Romero", 0, 0, "Tucumán"),
			("Agustina", "Díaz", 2, 1, "Córdoba"),
			("Federico", "Álvarez", 0, 1, "Neuquén"),
			("Lucía", "Torres", 1, 2, "Buenos Aires"),
			("Mateo", "Ruiz", 5, 2, "Santa Fe"),
		];
		var people = new List<Person>();
		foreach (var (first, last, role, sen, province) in rows)
		{
			people.Add(new Person
			{
				FirstName = first,
				LastName = last,
				Email = $"{Ascii(first)}.{Ascii(last)}@bassline.test",
				Phone = "+54 11 5555-" + (1000 + people.Count * 37).ToString(CultureInfo.InvariantCulture),
				HireDate = new DateOnly(2021 + people.Count % 4, 1 + people.Count % 12, 1),
				JobRoleId = jobRoles[role].Id,
				SeniorityId = seniorities[sen].Id,
				Province = province,
				Location = "Remoto",
			});
		}
		var laura = people[0];
		var martin = people[1];
		var sofia = people[2];
		var mateo = people[11];
		foreach (var p in people.Skip(1))
		{
			if (p == sofia || p == mateo)
				p.ManagerId = laura.Id;
			else
				p.ManagerId = people.IndexOf(p) % 2 == 0 ? mateo.Id : sofia.Id;
		}
		people.Add(new Person
		{
			FirstName = "Diego", LastName = "Herrera", Email = "diego.herrera@externo.test", HireDate = new DateOnly(2025, 3, 1),
			JobRoleId = jobRoles[0].Id, IsExternal = true, ExternalCompany = "Consultora Sur", ManagerId = sofia.Id, Province = "Salta",
		});
		// Management: sees every team, person, project and report without belonging to any team.
		people.Add(new Person
		{
			FirstName = "Andrés", LastName = "Molina", Email = "andres.molina@bassline.test", HireDate = new DateOnly(2020, 2, 1),
			JobRoleId = jobRoles[5].Id, SeniorityId = seniorities[2].Id, ManagerId = laura.Id, Province = "Buenos Aires", Location = "Remoto",
		});
		db.AddRange(people);
		for (var i = 0; i < people.Count; i++)
		{
			var monthly = 1_800_000m + i * 150_000m;
			db.Add(new PersonCostRate { PersonId = people[i].Id, ValidFrom = since, MonthlyCost = monthly, MonthlyHours = 168, HourlyCost = Math.Round(monthly / 168, 2) });
			// A third of the people got a raise last month: the cost report shows the change.
			if (i % 3 == 0)
			{
				var raised = Math.Round(monthly * 1.08m, 0);
				db.Add(new PersonCostRate { PersonId = people[i].Id, ValidFrom = currentMonth.AddMonths(-1), MonthlyCost = raised, MonthlyHours = 168, HourlyCost = Math.Round(raised / 168, 2) });
			}
		}

		Task<string> TeamName(string name) => FreeAsync(name, n => db.Set<Team>().AnyAsync(t => t.Name == n, cancellationToken));
		var platform = new Team { Name = await TeamName("Plataforma"), Description = "Backend, integraciones y DevOps", LeadPersonId = sofia.Id };
		var product = new Team { Name = await TeamName("Producto"), Description = "Diseño, análisis y QA", LeadPersonId = mateo.Id };
		var supportTeam = new Team { Name = await TeamName("Soporte"), Description = "Mesa de ayuda y mantenimiento de clientes", LeadPersonId = mateo.Id };
		foreach (var p in people.Where((_, i) => i is 1 or 2 or 3 or 7 or 9 or 12))
			platform.Members.Add(new TeamMember { PersonId = p.Id, From = new DateOnly(2024, 1, 1) });
		foreach (var p in people.Where((_, i) => i is 4 or 5 or 6 or 8 or 10 or 11))
			product.Members.Add(new TeamMember { PersonId = p.Id, From = new DateOnly(2024, 1, 1) });
		// Martín, Federico and Agustina are in two teams (the second one, Soporte).
		foreach (var p in people.Where((_, i) => i is 1 or 8 or 9 or 11))
			supportTeam.Members.Add(new TeamMember { PersonId = p.Id, From = new DateOnly(2025, 1, 1) });
		db.AddRange(platform, product, supportTeam);

		// Users: every person signs in with nombre.apellido and the development password.
		var roleIds = await db.Set<Role>().ToDictionaryAsync(r => r.Name, r => r.Id, cancellationToken);
		var userByPerson = new Dictionary<Guid, User>();
		var demoUsers = new List<DemoUser>();
		var passwordHash = PasswordHasher.Hash(Password);
		for (var i = 0; i < people.Count; i++)
		{
			var p = people[i];
			var role = i switch
			{
				0 => QuorumPermissions.Roles.Administrator,
				2 or 11 => QuorumPermissions.Roles.ProjectManager,
				10 => QuorumPermissions.Roles.HumanResources,
				4 => QuorumPermissions.Roles.Finance,
				13 => QuorumPermissions.Roles.Management,
				_ => QuorumPermissions.Roles.Collaborator,
			};
			if (!roleIds.TryGetValue(role, out var roleId))
				throw new InvalidOperationException($"The role {role} does not exist: the factory data must be seeded first.");
			var userName = await FreeAsync($"{Ascii(p.FirstName)}.{Ascii(p.LastName)}",
				n => db.Set<User>().AnyAsync(u => u.UserName.ToLower() == n, cancellationToken), (n, k) => n + k.ToString(CultureInfo.InvariantCulture));
			var user = new User { UserName = userName, DisplayName = p.FullName, Email = p.Email, PasswordHash = passwordHash, PersonId = p.Id, MustChangePassword = false };
			user.UserRoles.Add(new UserRole { RoleId = roleId });
			db.Add(user);
			userByPerson[p.Id] = user;
			demoUsers.Add(new DemoUser(userName, p.FullName, role));
		}
		var admin = userByPerson[laura.Id];
		var collaborator = userByPerson[martin.Id];
		var sofiaUser = userByPerson[sofia.Id];
		var mateoUser = userByPerson[mateo.Id];
		var luciaUser = userByPerson[people[10].Id];
		var finance = userByPerson[people[4].Id];

		// Clients and contracts.
		Task<string> ClientName(string name) => FreeAsync(name, n => db.Set<Client>().AnyAsync(c => c.Name == n, cancellationToken));
		var austral = new Client { Name = await ClientName("Banco Austral"), TaxId = "30-71234567-8", Industry = "Banca", Notes = "Cliente estratégico desde 2022." };
		var andino = new Client { Name = await ClientName("Grupo Andino Retail"), TaxId = "30-70987654-3", Industry = "Retail" };
		var litoral = new Client { Name = await ClientName("Cooperativa del Litoral"), TaxId = "30-65432198-1", Industry = "Servicios" };
		austral.Contacts.Add(new ClientContact { Name = "Paula Benítez", Email = "pbenitez@austral.test", Role = "Gerente de sistemas", ReceivesServiceReport = true });
		austral.Contacts.Add(new ClientContact { Name = "Ricardo Sosa", Email = "rsosa@austral.test", Role = "Compras" });
		andino.Contacts.Add(new ClientContact { Name = "Mariana Acosta", Email = "macosta@andino.test", Role = "Product owner", ReceivesServiceReport = true });
		litoral.Contacts.Add(new ClientContact { Name = "Héctor Villalba", Email = "hvillalba@litoral.test", Role = "Gerente general", ReceivesServiceReport = true });
		var australTm = new Contract { Name = "Evolutivo home banking", Code = "AUS-2026-01", StartDate = since, BillingMode = BillingMode.TimeAndMaterials, MonthlyHours = 1200 };
		australTm.Rates.Add(new ContractRate { JobRoleId = jobRoles[0].Id, HourlyRate = 32_000 });
		australTm.Rates.Add(new ContractRate { JobRoleId = jobRoles[3].Id, HourlyRate = 45_000 });
		australTm.Rates.Add(new ContractRate { JobRoleId = jobRoles[5].Id, HourlyRate = 48_000 });
		australTm.Rates.Add(new ContractRate { HourlyRate = 28_000 });
		austral.Contracts.Add(australTm);
		var andinoFixed = new Contract { Name = "E-commerce 2.0", Code = "AND-2026-02", StartDate = since.AddMonths(1), BillingMode = BillingMode.FixedPrice, TotalHours = 2400, FixedAmount = 85_000_000 };
		andino.Contracts.Add(andinoFixed);
		var litoralRetainer = new Contract { Name = "Soporte mensual", Code = "LIT-SOP", StartDate = since.AddMonths(-6), BillingMode = BillingMode.Retainer, MonthlyHours = 480, MonthlyFee = 9_500_000 };
		litoral.Contracts.Add(litoralRetainer);
		db.AddRange(austral, andino, litoral);

		// Projects.
		async Task<Project> NewProject(string code, string name, Client? client, Contract? contract, Person manager, ProjectStatus status, string color, decimal? budget, bool isInternal = false) =>
			new()
			{
				Code = await FreeAsync(code, n => db.Set<Project>().AnyAsync(p => p.Code == n, cancellationToken), (n, k) => $"{n}-{k.ToString(CultureInfo.InvariantCulture)}"),
				Name = name, ClientId = client?.Id, ContractId = contract?.Id, ManagerPersonId = manager.Id, StartDate = since.AddDays(14),
				Status = status, Color = color, BudgetHours = budget, BudgetAmount = budget * 30_000, IsInternal = isInternal, IsBillable = !isInternal,
				Description = $"Proyecto {name} para {(client?.Name ?? "Bassline")}.",
			};
		var projects = new List<Project>
		{
			await NewProject("AUS-HB", "Home banking Austral", austral, australTm, sofia, ProjectStatus.Active, "#2563eb", 3200),
			await NewProject("AUS-ONB", "Onboarding digital", austral, australTm, sofia, ProjectStatus.Active, "#0288d1", 1200),
			await NewProject("AND-ECM", "E-commerce Andino", andino, andinoFixed, mateo, ProjectStatus.Active, "#10B981", 2400),
			await NewProject("LIT-CRM", "CRM Cooperativa", litoral, litoralRetainer, mateo, ProjectStatus.Active, "#8b5cf6", 900),
			await NewProject("AND-BI", "Tablero comercial", andino, null, mateo, ProjectStatus.OnHold, "#F59E0B", 400),
			await NewProject("INT-QRM", "Quorum interno", null, null, laura, ProjectStatus.Active, "#6b7280", null, isInternal: true),
			await NewProject("LIT-MIG", "Migración de datos", litoral, null, sofia, ProjectStatus.Planned, "#ec4899", 300),
		};
		var internalProject = projects[5];
		// Main and second project of each person: the projects of their teams first (the four client projects with tasks are 0 to 3).
		(Project Main, Project Second) WorkOf(int i) => i switch
		{
			1 => (projects[0], projects[3]),
			8 or 11 => (projects[2], projects[3]),
			9 => (projects[1], projects[3]),
			2 or 3 or 7 or 12 => (projects[i % 2], projects[(i + 1) % 2]),
			4 or 6 => (projects[2], projects[3]),
			5 or 10 => (projects[2], projects[0]),
			_ => (projects[i % 4], projects[(i + 1) % 4]),
		};
		for (var i = 0; i < people.Count; i++)
		{
			var main = WorkOf(i).Main;
			main.Assignments.Add(new ProjectAssignment { PersonId = people[i].Id, From = since.AddDays(14), SoldAllocationPercent = 80, PlannedAllocationPercent = 70, JobRoleId = people[i].JobRoleId });
			var second = WorkOf(i).Second;
			second.Assignments.Add(new ProjectAssignment { PersonId = people[i].Id, From = since.AddMonths(1), SoldAllocationPercent = 20, PlannedAllocationPercent = 20, JobRoleId = people[i].JobRoleId });
			internalProject.Assignments.Add(new ProjectAssignment { PersonId = people[i].Id, From = since, SoldAllocationPercent = 0, PlannedAllocationPercent = i == 0 ? 50 : 10 });
		}
		projects[4].Assignments.Add(new ProjectAssignment { PersonId = people[4].Id, From = since.AddDays(14), To = firstMonday.AddDays(-1), SoldAllocationPercent = 50, PlannedAllocationPercent = 50, JobRoleId = people[4].JobRoleId });
		projects[6].Assignments.Add(new ProjectAssignment { PersonId = people[9].Id, From = currentMonth.AddMonths(1), SoldAllocationPercent = 60, PlannedAllocationPercent = 60, JobRoleId = people[9].JobRoleId });
		// Each project belongs to a team (the internal one, to nobody: the whole company logs hours there).
		foreach (var i in new[] { 0, 1, 6 })
			projects[i].TeamId = platform.Id;
		foreach (var i in new[] { 2, 4 })
			projects[i].TeamId = product.Id;
		projects[3].TeamId = supportTeam.Id;
		db.AddRange(projects);

		// One board connection per team: each lead configures their own and only the team sees it.
		var connection = new BoardConnection
		{
			TeamId = platform.Id, Name = "Azure DevOps Plataforma",
			Provider = BoardProvider.AzureDevOps, BaseUrl = "https://dev.azure.com/bassline", IsActive = true, LastSyncAt = now.AddHours(-2), LastSyncStatus = SyncStatus.Succeeded,
		};
		db.AddRange(
			connection,
			new BoardConnection
			{
				TeamId = product.Id, Name = "Jira Producto", Provider = BoardProvider.Jira, BaseUrl = "https://bassline-producto.atlassian.net",
				UserEmail = "mateo.ruiz@bassline.test", IsActive = true, LastSyncAt = now.AddHours(-5), LastSyncStatus = SyncStatus.Succeeded,
			},
			new BoardConnection
			{
				TeamId = supportTeam.Id, Name = "Azure DevOps Soporte", Provider = BoardProvider.AzureDevOps, BaseUrl = "https://dev.azure.com/bassline-soporte",
				IsActive = true, LastSyncAt = now.AddDays(-1), LastSyncStatus = SyncStatus.Failed, LastSyncErrorCode = ErrorCodes.Boards.AuthenticationFailed,
			});

		// Tasks: per client project, the first ones done along the period (the fixed price contract earns by progress), then in progress and to do.
		string[][] taskTitles =
		[
			["Login con biometría", "Transferencias programadas", "Pagos de servicios", "Alertas por push", "Límites de transferencia", "Ajustes de accesibilidad", "Turnos en sucursal", "Pruebas de regresión"],
			["Alta de cuentas en línea", "Validación de identidad", "Firma digital de contratos", "Carga de documentación", "Tablero de solicitudes", "Notificaciones por correo", "Pruebas de carga", "Manual de usuario"],
			["Carrito persistente", "Checkout en un paso", "Integración con Mercado Pago", "Catálogo con filtros", "Cupones de descuento", "Seguimiento de envíos", "Reseñas de productos", "Migrar a la nueva CDN"],
			["Reporte de socios", "Migrar padrón", "Agenda de visitas", "Campañas por correo", "Tablero de reclamos", "Integración con contabilidad", "Permisos por sucursal", "Exportar a Excel"],
		];
		var workItems = new List<WorkItem>();
		for (var p = 0; p < taskTitles.Length; p++)
		{
			var project = projects[p];
			for (var j = 0; j < taskTitles[p].Length; j++)
			{
				var category = j < 4 ? StateCategory.Done : StateCategory.ToDo;
				if (j is 4 or 5)
					category = StateCategory.InProgress;
				var assignee = people[(p + j * 4) % people.Count];
				decimal estimate = 24 + (j * 7 + p * 5) % 40;
				var sprint = 18 + Math.Min(j, 6);
				workItems.Add(new WorkItem
				{
					ProjectId = project.Id, Source = WorkItemSource.Internal, ExternalKey = $"{project.Code}-{(100 + j).ToString(CultureInfo.InvariantCulture)}", Title = taskTitles[p][j],
					Type = j % 3 == 0 ? "Bug" : "User Story", State = StateName(category), StateCategory = category,
					AssigneePersonId = assignee.Id, AssigneeName = assignee.FullName, OriginalEstimateHours = estimate,
					CompletedHours = category switch { StateCategory.Done => estimate, StateCategory.InProgress => estimate / 2, _ => 0 },
					RemainingHours = category switch { StateCategory.Done => 0, StateCategory.InProgress => estimate / 2, _ => estimate },
					SprintName = $"Sprint {sprint.ToString(CultureInfo.InvariantCulture)}",
					SprintStart = monday.AddDays(-14 * (24 - sprint)), SprintEnd = monday.AddDays(-14 * (24 - sprint) + 13),
					ClosedAt = category == StateCategory.Done ? At(firstMonday.AddDays(21 * j + 4 + p), 17) : null,
					Priority = (1 + j % 3).ToString(CultureInfo.InvariantCulture),
				});
			}
		}
		db.AddRange(workItems);

		// Absences (before the hours: approved days are not logged).
		var types = await db.Set<AbsenceType>().ToListAsync(cancellationToken);
		if (types.Count == 0)
			throw new InvalidOperationException("There are no absence types: the factory data must be seeded first.");
		AbsenceType Type(string name) => types.FirstOrDefault(t => t.Name == name) ?? types[0];
		AbsenceRequest Absence(Person person, string type, DateOnly start, DateOnly end, AbsenceStatus status, string? comment = null, string? decision = null)
		{
			var request = new AbsenceRequest
			{
				PersonId = person.Id, AbsenceTypeId = Type(type).Id, StartDate = start, EndDate = end, Days = end.DayNumber - start.DayNumber + 1, Status = status, Comment = comment,
			};
			if (status is AbsenceStatus.Approved or AbsenceStatus.Rejected)
			{
				request.DecidedById = (person.ManagerId is { } managerId ? userByPerson[managerId] : admin).Id;
				request.DecidedAt = At(start.AddDays(-10), 11);
				request.DecisionComment = decision;
			}
			return request;
		}
		var absences = new List<AbsenceRequest>
		{
			Absence(martin, "Vacaciones", monday.AddDays(14), monday.AddDays(18), AbsenceStatus.Pending, "Viaje familiar"),
			Absence(martin, "Examen", monday.AddDays(-20), monday.AddDays(-20), AbsenceStatus.Approved),
			Absence(people[3], "Vacaciones", monday.AddDays(2), monday.AddDays(8), AbsenceStatus.Approved),
			Absence(people[4], "Día de estudio", monday.AddDays(3), monday.AddDays(3), AbsenceStatus.Pending),
			Absence(people[6], "Mudanza", monday.AddDays(9), monday.AddDays(9), AbsenceStatus.Pending, "Mudanza a Palermo"),
			Absence(people[8], "Vacaciones", monday.AddDays(-30), monday.AddDays(-26), AbsenceStatus.Rejected, decision: "Cierre de sprint"),
			Absence(people[5], "Vacaciones", firstMonday.AddDays(28), firstMonday.AddDays(32), AbsenceStatus.Approved, "Vacaciones de primavera"),
			Absence(people[8], "Enfermedad", firstMonday.AddDays(44), firstMonday.AddDays(45), AbsenceStatus.Approved, "Gripe"),
			Absence(people[6], "Día de estudio", firstMonday.AddDays(23), firstMonday.AddDays(23), AbsenceStatus.Approved),
			Absence(people[9], "Vacaciones", firstMonday.AddDays(63), firstMonday.AddDays(67), AbsenceStatus.Approved),
			Absence(sofia, "Vacaciones", monday.AddDays(21), monday.AddDays(32), AbsenceStatus.Pending, "Fiestas en familia"),
			Absence(people[12], "Licencia sin goce", monday.AddDays(28), monday.AddDays(30), AbsenceStatus.Pending, "Trámite personal"),
		};
		db.AddRange(absences);
		foreach (var p in people)
			db.Add(new AbsenceBalance { PersonId = p.Id, AbsenceTypeId = Type("Vacaciones").Id, Year = today.Year, AllowanceDays = 14, CarriedOverDays = 3 });
		var absentDays = absences.Where(a => a.Status == AbsenceStatus.Approved)
			.SelectMany(a => Enumerable.Range(0, a.EndDate.DayNumber - a.StartDate.DayNumber + 1).Select(d => (a.PersonId, Date: a.StartDate.AddDays(d))))
			.ToHashSet();
		var holidays = await db.Set<Holiday>().Where(h => h.Date >= firstMonday && h.Date <= today).Select(h => new { h.Date, h.Province }).ToListAsync(cancellationToken);
		bool IsWorkingDay(Person person, DateOnly date) =>
			date.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && date <= today && !absentDays.Contains((person.Id, date))
			&& !holidays.Exists(h => h.Date == date && (h.Province == null || h.Province == person.Province));

		// Hours: old weeks approved, last week submitted (a third rejected), the current one in draft.
		// Fixed order: without it the hours of each activity type change between runs (the list comes in the order of the database).
		var activities = await db.Set<ActivityType>().OrderBy(a => a.Name).ToListAsync(cancellationToken);
		ActivityType? Activity(string name) => activities.Find(a => a.Name == name) ?? activities.FirstOrDefault();
		var development = Activity("Desarrollo");
		var meeting = Activity("Reunión");
		var support = Activity("Soporte");
		var training = Activity("Capacitación");
		var management = Activity("Gestión");
		var submittedWeeks = 0;
		for (var w = WeeksOfHours; w >= 0; w--)
		{
			var weekStart = monday.AddDays(-7 * w);
			for (var i = 0; i < people.Count; i++)
			{
				var person = people[i];
				var status = WeekStatus(w, i);
				var approver = person.ManagerId is { } managerId ? userByPerson[managerId] : admin;
				var sheet = new Timesheet { PersonId = person.Id, WeekStart = weekStart, Status = status, SubmittedAt = status == TimesheetStatus.Draft ? null : At(weekStart.AddDays(4), 18) };
				if (status is TimesheetStatus.Approved or TimesheetStatus.Rejected)
				{
					sheet.DecidedById = approver.Id;
					sheet.DecidedAt = At(weekStart.AddDays(7), 10);
				}
				if (status == TimesheetStatus.Rejected)
					sheet.RejectionReason = "Faltan comentarios en las reuniones.";
				if (status == TimesheetStatus.Submitted)
					submittedWeeks++;
				var (main, second) = WorkOf(i);
				var mainTasks = workItems.Where(x => x.ProjectId == main.Id).ToList();
				var task = mainTasks[(WeeksOfHours - w + i) % mainTasks.Count];
				var sheetRows = new List<(Guid ProjectId, Guid? WorkItemId, Guid? ActivityId)>();
				void Log(DateOnly date, Project project, WorkItem? item, ActivityType? activity, decimal hours, string comment)
				{
					sheet.Entries.Add(new TimeEntry
					{
						PersonId = person.Id, Date = date, ProjectId = project.Id, WorkItemId = item?.Id, ActivityTypeId = activity?.Id, Hours = hours, Comment = comment,
						IsBillable = project.IsBillable && !project.IsInternal && (activity?.IsBillableDefault ?? true),
					});
					if (!sheetRows.Contains((project.Id, item?.Id, activity?.Id)))
						sheetRows.Add((project.Id, item?.Id, activity?.Id));
				}
				for (var d = 0; d < 5; d++)
				{
					var date = weekStart.AddDays(d);
					if (!IsWorkingDay(person, date))
						continue;
					if (i == 0)
					{
						// The administrator splits the day between the main client and the internal management.
						Log(date, main, null, meeting, 4, "Seguimiento con el cliente");
						Log(date, internalProject, null, management, 4, "Gestión del área");
						continue;
					}
					Log(date, main, task, i % 4 == 3 ? support : development, 6, task.Title);
					if (d == 4 && w % 2 == 0)
						Log(date, internalProject, null, training, 2, "Capacitación interna");
					else
						Log(date, second, null, d == 0 ? meeting : development, d == 2 ? 3 : 2, d == 0 ? "Planificación semanal" : "Daily y revisión de avance");
				}
				db.Add(sheet);
				for (var r = 0; r < sheetRows.Count; r++)
					db.Add(new TimesheetRow { TimesheetId = sheet.Id, ProjectId = sheetRows[r].ProjectId, WorkItemId = sheetRows[r].WorkItemId, ActivityTypeId = sheetRows[r].ActivityId, Order = r });
			}
		}

		// Months whose days are all in approved weeks (everything before last week) are closed.
		var lastWeek = monday.AddDays(-7);
		var existingCloses = await db.Set<PeriodClose>().Select(c => new { c.Year, c.Month }).ToListAsync(cancellationToken);
		for (var month = new DateOnly(firstMonday.Year, firstMonday.Month, 1); month.AddMonths(1) <= lastWeek; month = month.AddMonths(1))
		{
			if (!existingCloses.Exists(c => c.Year == month.Year && c.Month == month.Month))
				db.Add(new PeriodClose { Year = month.Year, Month = month.Month, ClosedAt = At(month.AddMonths(1).AddDays(4), 12), ClosedById = finance.Id });
		}

		// Wall: HR announcements (one pinned with a banner and a form, answered and commented) and the walls of Plataforma and Producto.
		DateTimeOffset Ago(double days) => now.AddDays(-days);
		User U(int index) => userByPerson[people[index].Id];
		var announcements = await db.Set<Channel>().FirstAsync(c => c.Kind == ChannelKind.Announcements, cancellationToken);
		var platformChannel = new Channel { Kind = ChannelKind.Team, Name = platform.Name, TeamId = platform.Id };
		var productChannel = new Channel { Kind = ChannelKind.Team, Name = product.Name, TeamId = product.Id };
		db.AddRange(platformChannel, productChannel);

		var banner = DemoImage.Banner(new[] { (0x25, 0x63, 0xeb), (0x8b, 0x5c, 0xf6) });
		var bannerFile = new StoredFile
		{
			Name = "fiesta-fin-de-anio.png", ContentType = "image/png", Size = banner.Length, Content = banner, CreatedBy = luciaUser.Id,
			Sha256 = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(banner)),
		};
		db.Add(bannerFile);
		var party = new Post
		{
			ChannelId = announcements.Id, AuthorUserId = luciaUser.Id, IsAnnouncement = true, IsPinned = true, CreatedAt = Ago(2),
			Title = "Fiesta de fin de año: viernes 19 de diciembre",
			Body = "¡Nos juntamos a celebrar el año! Será en **La Terraza** (Av. Costanera 1200) desde las 20 h. Hay transporte desde la oficina a las 19:30.\n\nCompletá el formulario antes del **martes** así organizamos el catering y el transporte.",
		};
		party.Attachments.Add(new PostAttachment { FileId = bannerFile.Id });
		var attend = new PostQuestion { Position = 0, Text = "¿Venís a la fiesta?", Kind = QuestionKind.SingleChoice, Options = ["Sí", "No", "Todavía no sé"], IsRequired = true };
		var diet = new PostQuestion { Position = 1, Text = "Restricciones alimentarias", Kind = QuestionKind.MultipleChoice, Options = ["Vegetariana", "Vegana", "Sin TACC", "Ninguna"] };
		var transport = new PostQuestion { Position = 2, Text = "¿Usás el transporte desde la oficina? Contanos desde dónde salís", Kind = QuestionKind.Text };
		party.Questions.AddRange([attend, diet, transport]);
		party.Comments.Add(new Comment { AuthorUserId = U(3).Id, Body = "¡Buenísimo! ¿Se puede ir con acompañante?", CreatedAt = Ago(1.9) });
		party.Comments.Add(new Comment { AuthorUserId = luciaUser.Id, Body = "Esta vez es solo para el equipo, ¡pero hay sorteos!", CreatedAt = Ago(1.8) });
		party.Comments.Add(new Comment { AuthorUserId = U(6).Id, Body = "Ya respondí. ¿Hay opción sin TACC en el postre también?", CreatedAt = Ago(1.2) });
		party.Comments.Add(new Comment { AuthorUserId = collaborator.Id, Body = "Confirmado, ahí estaremos 🎉", CreatedAt = Ago(0.5) });
		(int Person, string Attend, string[] Diet, string? From)[] answers =
		[
			(1, "Sí", ["Ninguna"], "Desde la oficina"),
			(3, "Sí", ["Vegetariana"], null),
			(5, "Todavía no sé", [], null),
			(6, "Sí", ["Sin TACC"], "Desde la oficina"),
			(8, "No", [], null),
			(9, "Sí", ["Vegana"], "Voy directo"),
		];
		foreach (var (person, yes, food, from) in answers)
		{
			var response = new PostFormResponse { Post = party, UserId = U(person).Id, CreatedAt = Ago(1.5 - person * 0.1) };
			response.Answers.Add(new PostFormAnswer { Question = attend, Options = [yes] });
			if (food.Length > 0)
				response.Answers.Add(new PostFormAnswer { Question = diet, Options = [.. food] });
			if (from is not null)
				response.Answers.Add(new PostFormAnswer { Question = transport, Text = from });
			db.Add(response);
		}

		var summer = new Post
		{
			ChannelId = announcements.Id, AuthorUserId = luciaUser.Id, IsAnnouncement = true, CreatedAt = Ago(9),
			Title = "Vacaciones de verano",
			Body = "Recuerden pedir las vacaciones de enero y febrero antes de fin de mes desde **Ausencias**, así organizamos las guardias.",
		};
		summer.Comments.Add(new Comment { AuthorUserId = U(7).Id, Body = "¿Las guardias de enero ya están armadas?", CreatedAt = Ago(8) });
		var benefits = new Post
		{
			ChannelId = announcements.Id, AuthorUserId = luciaUser.Id, IsAnnouncement = true, CreatedAt = Ago(21),
			Title = "Nuevo beneficio: clases de inglés",
			Body = "Desde enero sumamos clases de inglés en la oficina, martes y jueves de 9 a 10. Anotate respondiendo este anuncio.",
		};
		benefits.Comments.Add(new Comment { AuthorUserId = U(9).Id, Body = "¡Me anoto!", CreatedAt = Ago(20) });
		benefits.Comments.Add(new Comment { AuthorUserId = U(4).Id, Body = "Yo también, los martes.", CreatedAt = Ago(19) });
		// Older than the recent window: stays in the history ("see previous posts").
		var welcome = new Post
		{
			ChannelId = announcements.Id, AuthorUserId = admin.Id, IsAnnouncement = true, CreatedAt = Ago(95),
			Title = "Bienvenidos a Quorum",
			Body = "Desde este mes cargamos las horas, las ausencias y los reportes semanales en **Quorum**.",
		};

		var retro = new Post { ChannelId = platformChannel.Id, AuthorUserId = sofiaUser.Id, CreatedAt = Ago(1), Title = "Retro del sprint 24", Body = "El jueves a las 16 h hacemos la retro en la sala grande. Traigan un punto para mejorar y uno para mantener." };
		retro.Comments.Add(new Comment { AuthorUserId = U(3).Id, Body = "Llevo lo de los ambientes de QA.", CreatedAt = Ago(0.8) });
		var release = new Post { ChannelId = platformChannel.Id, AuthorUserId = sofiaUser.Id, CreatedAt = Ago(6), Title = "Salimos a producción con transferencias programadas", Body = "Gracias a todo el equipo por el esfuerzo del sprint. El cliente quedó muy conforme con la demo." };
		release.Comments.Add(new Comment { AuthorUserId = collaborator.Id, Body = "¡Excelente trabajo, equipo!", CreatedAt = Ago(5.5) });
		release.Comments.Add(new Comment { AuthorUserId = U(9).Id, Body = "Sumemos la lección aprendida al tablero.", CreatedAt = Ago(5) });
		var checkout = new Post { ChannelId = productChannel.Id, AuthorUserId = mateoUser.Id, CreatedAt = Ago(3), Body = "Subí los prototipos del checkout a Figma. Espero comentarios hasta el viernes." };
		checkout.Comments.Add(new Comment { AuthorUserId = U(8).Id, Body = "Los reviso mañana con el plan de pruebas.", CreatedAt = Ago(2.5) });
		var planning = new Post { ChannelId = productChannel.Id, AuthorUserId = mateoUser.Id, CreatedAt = Ago(12), Title = "Planificación del trimestre", Body = "El lunes 10 h revisamos el roadmap del E-commerce Andino. Lleven las estimaciones actualizadas." };
		db.AddRange(party, summer, benefits, welcome, retro, release, checkout, planning);

		// Weekly RAG of the last two months.
		var factors = await db.Set<RagFactor>().Where(f => f.IsActive).ToListAsync(cancellationToken);
		RagStatus[] pattern = [RagStatus.Green, RagStatus.Amber, RagStatus.Green, RagStatus.Red];
		for (var p = 0; p < 4; p++)
		{
			var author = userByPerson[projects[p].ManagerPersonId!.Value];
			for (var w = 8; w >= 1; w--)
			{
				var overall = pattern[(p + w) % pattern.Length];
				var report = new RagReport
				{
					ProjectId = projects[p].Id, WeekStart = monday.AddDays(-7 * w), ComputedStatus = overall, OverallStatus = overall, AuthorUserId = author.Id,
					Summary = "Avance según lo planificado; seguimos de cerca la integración con el proveedor.", Achievements = "Demo aprobada por el cliente.",
					Risks = overall == RagStatus.Green ? null : "Demora en accesos al ambiente de QA.", NextSteps = "Cerrar el sprint y planificar el siguiente.",
					PublishedAt = At(monday.AddDays(-7 * w + 4), 17),
				};
				foreach (var f in factors)
					report.Items.Add(new RagReportItem { RagFactorId = f.Id, Status = f.Order % 3 == 0 ? overall : RagStatus.Green, Comment = f.Order % 2 == 0 ? "Sin desvíos." : null });
				db.Add(report);
			}
		}

		// Overhead costs of every month with hours.
		for (var month = new DateOnly(firstMonday.Year, firstMonday.Month, 1); month <= currentMonth; month = month.AddMonths(1))
		{
			db.AddRange(
				new OverheadCost { Month = month, Category = "Oficina", Description = "Alquiler y servicios", Amount = 3_200_000 },
				new OverheadCost { Month = month, Category = "Licencias", Description = "Herramientas de desarrollo", Amount = 1_150_000 });
		}
		db.Add(new OverheadCost { Month = currentMonth, Category = "Viáticos", Description = "Viaje a la sede del cliente", Amount = 640_000, ProjectId = projects[2].Id });

		// Feedback.
		var existingCategories = await db.Set<FeedbackCategory>().Include(c => c.Criteria).ToListAsync(cancellationToken);
		FeedbackCategory Category(string name, int order, params string[] criteria)
		{
			var category = existingCategories.Find(c => c.Name == name);
			if (category is null)
			{
				category = new FeedbackCategory { Name = name, Order = order };
				for (var c = 0; c < criteria.Length; c++)
					category.Criteria.Add(new FeedbackCriterion { Name = criteria[c], Order = c });
				db.Add(category);
			}
			return category;
		}
		var criteriaList = new[]
		{
			Category("Técnica", 0, "Calidad del código", "Conocimiento del dominio", "Resolución de problemas"),
			Category("Colaboración", 1, "Comunicación", "Trabajo en equipo", "Compromiso con el cliente"),
		}.SelectMany(c => c.Criteria).Where(c => c.IsActive).ToList();
		var cycle = new FeedbackCycle { Name = $"Evaluación anual {today.Year.ToString(CultureInfo.InvariantCulture)}", StartDate = today.AddDays(-45), EndDate = today.AddDays(15), Status = FeedbackCycleStatus.Open };
		var review = new FeedbackReview { PersonId = martin.Id, ReviewerPersonId = sofia.Id, Status = FeedbackReviewStatus.Shared, Strengths = "Muy buena comunicación con el cliente.", Improvements = "Documentar las decisiones técnicas.", Goals = "Liderar el módulo de transferencias.", SharedAt = now.AddDays(-3) };
		for (var c = 0; c < criteriaList.Count; c++)
			review.Scores.Add(new FeedbackScore { CriterionId = criteriaList[c].Id, Rating = c % 3 == 1 ? FeedbackRating.Excellent : FeedbackRating.Good });
		cycle.Reviews.Add(review);
		cycle.Reviews.Add(new FeedbackReview { PersonId = people[3].Id, ReviewerPersonId = sofia.Id, Status = FeedbackReviewStatus.InProgress, Strengths = "Referente técnico del equipo." });
		cycle.Reviews.Add(new FeedbackReview { PersonId = people[4].Id, ReviewerPersonId = mateo.Id, Status = FeedbackReviewStatus.Pending });
		cycle.Reviews.Add(new FeedbackReview { PersonId = people[5].Id, ReviewerPersonId = mateo.Id, Status = FeedbackReviewStatus.Pending });
		cycle.Reviews.Add(new FeedbackReview { PersonId = people[7].Id, ReviewerPersonId = sofia.Id, Status = FeedbackReviewStatus.Pending });
		db.Add(cycle);

		// HR incidents.
		db.AddRange(
			new HrIncident { SubjectPersonId = people[7].Id, ReporterUserId = sofiaUser.Id, Title = "Llegadas tarde reiteradas a la daily", Description = "Tres veces en las últimas dos semanas.", Category = "Conducta", OccurredOn = today.AddDays(-6), Severity = IncidentSeverity.Low, Status = IncidentStatus.Open },
			new HrIncident { SubjectPersonId = people[9].Id, ReporterUserId = admin.Id, Title = "Conflicto con el cliente en la reunión de avance", Description = "Se pidió mediación de RRHH.", Category = "Clima laboral", OccurredOn = today.AddDays(-15), Severity = IncidentSeverity.Medium, Status = IncidentStatus.InReview, IsConfidential = true },
			new HrIncident { SubjectPersonId = people[5].Id, ReporterUserId = admin.Id, Title = "Equipo dañado en traslado", Description = "Pantalla rota de la notebook asignada.", Category = "Equipamiento", OccurredOn = today.AddDays(-40), Severity = IncidentSeverity.High, Status = IncidentStatus.Resolved, ResolvedAt = now.AddDays(-30) },
			new HrIncident { SubjectPersonId = people[12].Id, ReporterUserId = luciaUser.Id, Title = "Acceso a sistemas del cliente sin acuerdo de confidencialidad", Description = "Falta el acuerdo firmado por la consultora.", Category = "Cumplimiento", OccurredOn = today.AddDays(-3), Severity = IncidentSeverity.Medium, Status = IncidentStatus.Open });

		// Inventory: a notebook per person, some monitors and phones, one in repair and one available.
		var assets = new List<Asset>();
		var takenCodes = (await db.Set<Asset>().Select(a => a.Code).ToListAsync(cancellationToken)).ToHashSet(StringComparer.OrdinalIgnoreCase);
		var nextCode = 1;
		string AssetCode()
		{
			string code;
			do
				code = $"BSL-{(nextCode++).ToString("000", CultureInfo.InvariantCulture)}";
			while (takenCodes.Contains(code));
			return code;
		}
		void NewAsset(AssetType type, string brand, string model, int index, AssetStatus status, Person? holder)
		{
			var purchased = since.AddMonths(-(index % 12)).AddDays(9);
			var asset = new Asset
			{
				Code = AssetCode(), Type = type, Brand = brand, Model = model, SerialNumber = $"SN{(48213 + index * 17).ToString(CultureInfo.InvariantCulture)}",
				PurchaseDate = purchased, PurchaseCost = (type == AssetType.Laptop ? 1_900_000 : 450_000) + index * 30_000, Status = status,
			};
			if (holder is not null)
				asset.Assignments.Add(new AssetAssignment { PersonId = holder.Id, From = purchased.AddDays(5) });
			assets.Add(asset);
		}
		(string Brand, string Model)[] laptops = [("Lenovo", "ThinkPad T14 Gen 4"), ("Apple", "MacBook Pro 14"), ("Dell", "Latitude 5440")];
		for (var i = 0; i < people.Count; i++)
			NewAsset(AssetType.Laptop, laptops[i % 3].Brand, laptops[i % 3].Model, i, AssetStatus.Assigned, people[i]);
		NewAsset(AssetType.Monitor, "LG", "27UP850 27\"", 20, AssetStatus.Assigned, martin);
		NewAsset(AssetType.Monitor, "Dell", "P2423D 24\"", 21, AssetStatus.Assigned, sofia);
		NewAsset(AssetType.Phone, "Samsung", "Galaxy A54", 22, AssetStatus.Assigned, laura);
		NewAsset(AssetType.Peripheral, "Logitech", "MX Keys", 23, AssetStatus.Assigned, people[6]);
		NewAsset(AssetType.Laptop, "Lenovo", "ThinkPad E14", 24, AssetStatus.Repair, null);
		NewAsset(AssetType.Other, "Jabra", "Evolve2 65", 25, AssetStatus.Available, null);
		db.AddRange(assets);
		var jira = new SoftwareSubscription { Name = "Jira Software", Vendor = "Atlassian", Seats = 25, Cost = 180_000, BillingPeriod = BillingPeriod.Monthly, StartDate = since.AddMonths(-6), RenewalDate = today.AddDays(20) };
		foreach (var p in people)
			jira.Assignments.Add(new SoftwareSubscriptionAssignment { PersonId = p.Id, From = since.AddMonths(-6) });
		var figma = new SoftwareSubscription { Name = "Figma Professional", Vendor = "Figma", Seats = 4, Cost = 540_000, BillingPeriod = BillingPeriod.Annual, StartDate = since, RenewalDate = since.AddYears(1) };
		figma.Assignments.Add(new SoftwareSubscriptionAssignment { PersonId = people[6].Id, From = since });
		var copilot = new SoftwareSubscription { Name = "GitHub Copilot", Vendor = "GitHub", Seats = 12, Cost = 210_000, BillingPeriod = BillingPeriod.Monthly, StartDate = since };
		foreach (var p in people.Where(p => p.JobRoleId == jobRoles[0].Id || p.JobRoleId == jobRoles[3].Id))
			copilot.Assignments.Add(new SoftwareSubscriptionAssignment { PersonId = p.Id, From = since });
		db.AddRange(jira, figma, copilot);

		// Notifications.
		db.AddRange(
			new Notification { UserId = collaborator.Id, Kind = "absences.decided", Title = "Tu examen fue aprobado", Link = "/absences" },
			new Notification { UserId = collaborator.Id, Kind = "communication.comment", Title = "Sofía Fernández comentó tu publicación", Link = "/wall" },
			new Notification { UserId = collaborator.Id, Kind = "hours.weekRejected", Title = "La semana anterior fue rechazada", Body = "Faltan comentarios en las reuniones.", Link = "/hours", IsRead = true, ReadAt = now.AddDays(-2) },
			new Notification { UserId = admin.Id, Kind = "absences.requested", Title = "Martín Pérez pidió vacaciones", Link = "/team" },
			new Notification { UserId = admin.Id, Kind = "hours.weekSubmitted", Title = $"Hay {submittedWeeks.ToString(CultureInfo.InvariantCulture)} semanas para aprobar", Link = "/team" },
			new Notification { UserId = sofiaUser.Id, Kind = "hours.weekSubmitted", Title = "Tu equipo envió las horas de la semana pasada", Link = "/team" },
			new Notification { UserId = sofiaUser.Id, Kind = "absences.requested", Title = "Camila Sánchez pidió un día por mudanza", Link = "/team" },
			new Notification { UserId = mateoUser.Id, Kind = "communication.comment", Title = "Agustina Díaz comentó tu publicación", Link = "/wall" },
			new Notification { UserId = luciaUser.Id, Kind = "absences.requested", Title = "Diego Herrera pidió licencia sin goce", Link = "/absences" },
			new Notification { UserId = userByPerson[people[3].Id].Id, Kind = "absences.decided", Title = "Tus vacaciones fueron aprobadas", Link = "/absences" });

		db.Add(new SystemSetting { Key = MarkerKey, Value = now.ToString("O", CultureInfo.InvariantCulture), Type = SettingType.String });

		await db.SaveChangesAsync(cancellationToken);
		return new Ids(projects[0].Id, austral.Id, martin.Id, assets[0].Id, review.Id, connection.Id, demoUsers);
	}

	/// <summary>Weeks before the last one approved; the last one submitted (a third rejected); the current one in draft.</summary>
	private static TimesheetStatus WeekStatus(int weeksAgo, int personIndex) => weeksAgo switch
	{
		0 => TimesheetStatus.Draft,
		1 => personIndex % 3 == 0 ? TimesheetStatus.Rejected : TimesheetStatus.Submitted,
		_ => TimesheetStatus.Approved,
	};

	private static string StateName(StateCategory category) => category switch
	{
		StateCategory.Done => "Done",
		StateCategory.InProgress => "Active",
		_ => "New",
	};

	private static T Added<T>(QuorumDbContext db, T entity) where T : class
	{
		db.Add(entity);
		return entity;
	}

	/// <summary>The candidate or, if it is taken, the first free variant (by default "name 2", "name 3"...).</summary>
	private static async Task<string> FreeAsync(string candidate, Func<string, Task<bool>> taken, Func<string, int, string>? variant = null)
	{
		variant ??= (n, i) => $"{n} {i.ToString(CultureInfo.InvariantCulture)}";
		var name = candidate;
		var i = 2;
		while (await taken(name))
			name = variant(candidate, i++);
		return name;
	}

	private static string Ascii(string value) =>
		new string(value.Normalize(System.Text.NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray()).ToLowerInvariant();
}
