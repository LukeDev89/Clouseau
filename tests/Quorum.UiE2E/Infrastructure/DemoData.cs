using Microsoft.EntityFrameworkCore;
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
using Quorum.Model.TimeTracking;
using Quorum.Persistence.Context;
using Quorum.Testing;

namespace Quorum.UiE2E.Infrastructure;

/// <summary>
/// Realistic company written straight to the database for the visual audit (<see cref="UiAuditFixture"/>): people with roles and costs, teams,
/// clients with contracts, projects with assignments and tasks, four weeks of hours, absences, wall posts with comments, weekly RAG reports,
/// feedback, HR incidents, inventory and notifications. Dates are relative to the API clock.
/// </summary>
public static class DemoData
{
	public const string AdminUser = "laura.gomez";
	public const string CollaboratorUser = "martin.perez";

	public sealed record Ids(Guid ProjectId, Guid ClientId, Guid PersonId, Guid AssetId, Guid ReviewId, Guid BoardConnectionId);

	public static async Task<Ids> SeedAsync(QuorumDbContext db, DateOnly today)
	{
		var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));

		string[] roleNames = ["Desarrollador", "Analista funcional", "QA", "Líder técnico", "Diseñadora UX", "Gerente de proyecto"];
		string[] roleColors = ["#2563eb", "#8b5cf6", "#10B981", "#F59E0B", "#ec4899", "#0288d1"];
		var jobRoles = roleNames.Select((n, i) => new JobRole { Name = n, Hierarchy = i, Color = roleColors[i] }).ToList();
		db.AddRange(jobRoles);
		var seniorities = new[] { "Junior", "Semi Senior", "Senior" }.Select((n, i) => new Seniority { Name = n, Order = i }).ToList();
		db.AddRange(seniorities);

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
			var person = new Person
			{
				FirstName = first,
				LastName = last,
				Email = $"{Ascii(first)}.{Ascii(last)}@bassline.test",
				Phone = "+54 11 5555-" + (1000 + people.Count * 37).ToString(System.Globalization.CultureInfo.InvariantCulture),
				HireDate = new DateOnly(2021 + people.Count % 4, 1 + people.Count % 12, 1),
				JobRoleId = jobRoles[role].Id,
				SeniorityId = seniorities[sen].Id,
				Province = province,
				Location = "Remoto",
			};
			people.Add(person);
		}
		var laura = people[0];
		var martin = people[1];
		var sofia = people[2];
		var mateo = people[11];
		foreach (var p in people.Skip(1))
			p.ManagerId = p == sofia || p == mateo ? laura.Id : (people.IndexOf(p) % 2 == 0 ? mateo.Id : sofia.Id);
		people.Add(new Person
		{
			FirstName = "Diego", LastName = "Herrera", Email = "diego.herrera@externo.test", HireDate = new DateOnly(2025, 3, 1),
			JobRoleId = jobRoles[0].Id, IsExternal = true, ExternalCompany = "Consultora Sur", ManagerId = sofia.Id, Province = "Salta",
		});
		db.AddRange(people);
		foreach (var p in people)
		{
			var monthly = 1_800_000m + people.IndexOf(p) * 150_000m;
			db.Add(new PersonCostRate { PersonId = p.Id, ValidFrom = new DateOnly(today.Year, 1, 1), MonthlyCost = monthly, MonthlyHours = 168, HourlyCost = Math.Round(monthly / 168, 2) });
		}

		var platform = new Team { Name = "Plataforma", Description = "Backend, integraciones y DevOps", LeadPersonId = sofia.Id };
		var product = new Team { Name = "Producto", Description = "Diseño, análisis y QA", LeadPersonId = mateo.Id };
		foreach (var p in people.Where((_, i) => i is 1 or 2 or 3 or 7 or 9 or 12))
			platform.Members.Add(new TeamMember { PersonId = p.Id, From = new DateOnly(2024, 1, 1) });
		foreach (var p in people.Where((_, i) => i is 4 or 5 or 6 or 8 or 10 or 11))
			product.Members.Add(new TeamMember { PersonId = p.Id, From = new DateOnly(2024, 1, 1) });
		db.AddRange(platform, product);

		var admin = await TestData.UserAsync(db, AdminUser, laura.Id, roles: QuorumPermissions.Roles.Administrator);
		admin.DisplayName = laura.FullName;
		var collaborator = await TestData.UserAsync(db, CollaboratorUser, martin.Id, roles: QuorumPermissions.Roles.Collaborator);
		collaborator.DisplayName = martin.FullName;
		var sofiaUser = await TestData.UserAsync(db, "sofia.fernandez", sofia.Id, roles: QuorumPermissions.Roles.ProjectManager);
		sofiaUser.DisplayName = sofia.FullName;
		var users = new List<Quorum.Model.Security.User> { admin, collaborator, sofiaUser };
		foreach (var p in people.Skip(3).Take(6))
		{
			var u = await TestData.UserAsync(db, $"{Ascii(p.FirstName)}.{Ascii(p.LastName)}", p.Id, roles: QuorumPermissions.Roles.Collaborator);
			u.DisplayName = p.FullName;
			users.Add(u);
		}

		// Clients and contracts.
		var austral = new Client { Name = "Banco Austral", TaxId = "30-71234567-8", Industry = "Banca", Notes = "Cliente estratégico desde 2022." };
		var andino = new Client { Name = "Grupo Andino Retail", TaxId = "30-70987654-3", Industry = "Retail" };
		var litoral = new Client { Name = "Cooperativa del Litoral", TaxId = "30-65432198-1", Industry = "Servicios" };
		austral.Contacts.Add(new ClientContact { Name = "Paula Benítez", Email = "pbenitez@austral.test", Role = "Gerente de sistemas", ReceivesServiceReport = true });
		austral.Contacts.Add(new ClientContact { Name = "Ricardo Sosa", Email = "rsosa@austral.test", Role = "Compras" });
		andino.Contacts.Add(new ClientContact { Name = "Mariana Acosta", Email = "macosta@andino.test", Role = "Product owner", ReceivesServiceReport = true });
		var australTm = new Contract { Name = "Evolutivo home banking", Code = "AUS-2026-01", StartDate = new DateOnly(today.Year, 1, 1), BillingMode = BillingMode.TimeAndMaterials, MonthlyHours = 640 };
		australTm.Rates.Add(new ContractRate { JobRoleId = jobRoles[0].Id, HourlyRate = 32_000 });
		australTm.Rates.Add(new ContractRate { JobRoleId = jobRoles[3].Id, HourlyRate = 45_000 });
		australTm.Rates.Add(new ContractRate { HourlyRate = 28_000 });
		austral.Contracts.Add(australTm);
		var andinoFixed = new Contract { Name = "E-commerce 2.0", Code = "AND-2026-02", StartDate = new DateOnly(today.Year, 2, 1), BillingMode = BillingMode.FixedPrice, TotalHours = 2400, FixedAmount = 85_000_000 };
		andino.Contracts.Add(andinoFixed);
		var litoralRetainer = new Contract { Name = "Soporte mensual", Code = "LIT-SOP", StartDate = new DateOnly(today.Year - 1, 6, 1), BillingMode = BillingMode.Retainer, MonthlyHours = 120, MonthlyFee = 4_500_000 };
		litoral.Contracts.Add(litoralRetainer);
		db.AddRange(austral, andino, litoral);

		// Projects.
		Project NewProject(string code, string name, Client? client, Contract? contract, Person manager, ProjectStatus status, string color, decimal? budget, bool isInternal = false) =>
			new()
			{
				Code = code, Name = name, ClientId = client?.Id, ContractId = contract?.Id, ManagerPersonId = manager.Id, StartDate = new DateOnly(today.Year, 1, 15),
				Status = status, Color = color, BudgetHours = budget, BudgetAmount = budget * 30_000, IsInternal = isInternal, IsBillable = !isInternal,
				Description = $"Proyecto {name} para {(client?.Name ?? "Bassline")}.",
			};
		var projects = new List<Project>
		{
			NewProject("AUS-HB", "Home banking Austral", austral, australTm, sofia, ProjectStatus.Active, "#2563eb", 3200),
			NewProject("AUS-ONB", "Onboarding digital", austral, australTm, sofia, ProjectStatus.Active, "#0288d1", 1200),
			NewProject("AND-ECM", "E-commerce Andino", andino, andinoFixed, mateo, ProjectStatus.Active, "#10B981", 2400),
			NewProject("LIT-CRM", "CRM Cooperativa", litoral, litoralRetainer, mateo, ProjectStatus.Active, "#8b5cf6", 900),
			NewProject("AND-BI", "Tablero comercial", andino, null, mateo, ProjectStatus.OnHold, "#F59E0B", 400),
			NewProject("INT-QRM", "Quorum interno", null, null, laura, ProjectStatus.Active, "#6b7280", null, isInternal: true),
			NewProject("LIT-MIG", "Migración de datos", litoral, null, sofia, ProjectStatus.Planned, "#ec4899", 300),
		};
		for (var i = 0; i < people.Count; i++)
		{
			var main = projects[i % 4];
			main.Assignments.Add(new ProjectAssignment { PersonId = people[i].Id, From = new DateOnly(today.Year, 1, 15), SoldAllocationPercent = 80, PlannedAllocationPercent = 70, JobRoleId = people[i].JobRoleId });
			var second = projects[(i + 1) % 4];
			second.Assignments.Add(new ProjectAssignment { PersonId = people[i].Id, From = new DateOnly(today.Year, 2, 1), SoldAllocationPercent = 20, PlannedAllocationPercent = 30, JobRoleId = people[i].JobRoleId });
		}
		projects[5].Assignments.Add(new ProjectAssignment { PersonId = laura.Id, From = new DateOnly(today.Year, 1, 1), SoldAllocationPercent = 0, PlannedAllocationPercent = 50 });
		db.AddRange(projects);

		var connection = new BoardConnection { Name = "Azure DevOps Bassline", Provider = BoardProvider.AzureDevOps, BaseUrl = "https://dev.azure.com/bassline", IsActive = true, LastSyncAt = DateTimeOffset.UtcNow.AddHours(-2), LastSyncStatus = SyncStatus.Succeeded };
		db.Add(connection);

		string[] taskTitles = ["Login con biometría", "Transferencias programadas", "Alta de cuentas en línea", "Carrito persistente", "Checkout en un paso", "Integración con Mercado Pago", "Reporte de socios", "Migrar padrón", "Ajustes de accesibilidad", "Pruebas de regresión"];
		var workItems = new List<WorkItem>();
		for (var i = 0; i < taskTitles.Length; i++)
		{
			var project = projects[i % 4];
			workItems.Add(new WorkItem
			{
				ProjectId = project.Id, Source = WorkItemSource.Internal, ExternalKey = $"{project.Code}-{100 + i}", Title = taskTitles[i], Type = i % 3 == 0 ? "Bug" : "User Story",
				State = i % 3 == 0 ? "Active" : "New", StateCategory = i % 3 == 0 ? StateCategory.InProgress : StateCategory.ToDo, AssigneePersonId = people[i % people.Count].Id,
				AssigneeName = people[i % people.Count].FullName, OriginalEstimateHours = 16, RemainingHours = 8, CompletedHours = 8, SprintName = "Sprint 24",
			});
		}
		db.AddRange(workItems);

		// Fixed order: without it the hours of each activity type change between runs (the list comes in the order of the database).
		var activities = await db.Set<ActivityType>().OrderBy(a => a.Name).ToListAsync();
		// Four weeks of hours per person: old weeks approved, last week submitted, the current one in draft.
		for (var w = 4; w >= 0; w--)
		{
			var weekStart = monday.AddDays(-7 * w);
			for (var i = 0; i < people.Count; i++)
			{
				var person = people[i];
				var status = w >= 2 ? TimesheetStatus.Approved : w == 1 ? (i % 3 == 0 ? TimesheetStatus.Rejected : TimesheetStatus.Submitted) : TimesheetStatus.Draft;
				var sheet = new Timesheet { PersonId = person.Id, WeekStart = weekStart, Status = status, SubmittedAt = status == TimesheetStatus.Draft ? null : DateTimeOffset.UtcNow.AddDays(-7 * w + 5) };
				if (status == TimesheetStatus.Rejected)
					sheet.RejectionReason = "Faltan comentarios en las reuniones.";
				var main = projects[i % 4];
				var second = projects[(i + 1) % 4];
				var lastDay = w == 0 ? Math.Min(5, today.DayNumber - weekStart.DayNumber + 1) : 5;
				for (var d = 0; d < lastDay; d++)
				{
					var date = weekStart.AddDays(d);
					var task = workItems.FirstOrDefault(x => x.ProjectId == main.Id);
					sheet.Entries.Add(new TimeEntry { PersonId = person.Id, Date = date, ProjectId = main.Id, WorkItemId = task?.Id, ActivityTypeId = activities[0].Id, Hours = 6, IsBillable = true, Comment = task?.Title });
					sheet.Entries.Add(new TimeEntry { PersonId = person.Id, Date = date, ProjectId = second.Id, ActivityTypeId = activities[(d + i) % activities.Count].Id, Hours = d == 2 ? 3 : 2, IsBillable = true, Comment = "Daily y revisión de avance" });
				}
				db.Add(sheet);
				db.Add(new TimesheetRow { TimesheetId = sheet.Id, ProjectId = main.Id, WorkItemId = workItems.FirstOrDefault(x => x.ProjectId == main.Id)?.Id, ActivityTypeId = activities[0].Id, Order = 0 });
				db.Add(new TimesheetRow { TimesheetId = sheet.Id, ProjectId = second.Id, ActivityTypeId = activities[1].Id, Order = 1 });
			}
		}

		// Absences.
		var types = await db.Set<AbsenceType>().ToListAsync();
		AbsenceType Type(string name) => types.First(t => t.Name == name);
		db.AddRange(
			new AbsenceRequest { PersonId = martin.Id, AbsenceTypeId = Type("Vacaciones").Id, StartDate = monday.AddDays(14), EndDate = monday.AddDays(18), Days = 5, Status = AbsenceStatus.Pending, Comment = "Viaje familiar" },
			new AbsenceRequest { PersonId = martin.Id, AbsenceTypeId = Type("Examen").Id, StartDate = monday.AddDays(-20), EndDate = monday.AddDays(-20), Days = 1, Status = AbsenceStatus.Approved, DecidedById = admin.Id, DecidedAt = DateTimeOffset.UtcNow.AddDays(-25) },
			new AbsenceRequest { PersonId = people[3].Id, AbsenceTypeId = Type("Vacaciones").Id, StartDate = monday.AddDays(2), EndDate = monday.AddDays(8), Days = 7, Status = AbsenceStatus.Approved, DecidedById = admin.Id, DecidedAt = DateTimeOffset.UtcNow.AddDays(-10) },
			new AbsenceRequest { PersonId = people[4].Id, AbsenceTypeId = Type("Día de estudio").Id, StartDate = monday.AddDays(3), EndDate = monday.AddDays(3), Days = 1, Status = AbsenceStatus.Pending },
			new AbsenceRequest { PersonId = people[6].Id, AbsenceTypeId = Type("Mudanza").Id, StartDate = monday.AddDays(9), EndDate = monday.AddDays(9), Days = 1, Status = AbsenceStatus.Pending, Comment = "Mudanza a Palermo" },
			new AbsenceRequest { PersonId = people[8].Id, AbsenceTypeId = Type("Vacaciones").Id, StartDate = monday.AddDays(-30), EndDate = monday.AddDays(-26), Days = 5, Status = AbsenceStatus.Rejected, DecidedById = admin.Id, DecidedAt = DateTimeOffset.UtcNow.AddDays(-40), DecisionComment = "Cierre de sprint" });
		foreach (var p in people)
			db.Add(new AbsenceBalance { PersonId = p.Id, AbsenceTypeId = Type("Vacaciones").Id, Year = today.Year, AllowanceDays = 14, CarriedOverDays = 3 });

		// Wall.
		var general = await db.Set<Channel>().FirstAsync(c => c.Kind == ChannelKind.General);
		var announcements = await db.Set<Channel>().FirstAsync(c => c.Kind == ChannelKind.Announcements);
		var teamChannel = new Channel { Kind = ChannelKind.Team, Name = "Plataforma", TeamId = platform.Id };
		var projectChannel = new Channel { Kind = ChannelKind.Project, Name = "Home banking Austral", ProjectId = projects[0].Id };
		db.AddRange(teamChannel, projectChannel);
		var welcome = new Post { ChannelId = announcements.Id, AuthorUserId = admin.Id, IsAnnouncement = true, IsPinned = true, Title = "Bienvenidos a Quorum", Body = "Desde este mes cargamos las horas, las ausencias y los reportes semanales en **Quorum**. Cualquier duda, escriban en #General." };
		var release = new Post { ChannelId = general.Id, AuthorUserId = sofiaUser.Id, Title = "Salimos a producción con transferencias programadas", Body = "Gracias a todo el equipo de Plataforma por el esfuerzo del sprint. El cliente quedó muy conforme con la demo." };
		var question = new Post { ChannelId = general.Id, AuthorUserId = collaborator.Id, Body = "¿Alguien tiene a mano la guía para configurar la VPN del Banco Austral? La versión que tengo es del año pasado." };
		var teamPost = new Post { ChannelId = teamChannel.Id, AuthorUserId = users[3].Id, Body = "El jueves hacemos la retro del sprint 24 a las 16 h." };
		release.Comments.Add(new Comment { AuthorUserId = collaborator.Id, Body = "¡Excelente trabajo, equipo!" });
		release.Comments.Add(new Comment { AuthorUserId = admin.Id, Body = "Muy bien. Sumemos la lección aprendida al tablero." });
		question.Comments.Add(new Comment { AuthorUserId = sofiaUser.Id, Body = "Te la paso por correo, está en la carpeta compartida del proyecto." });
		db.AddRange(welcome, release, question, teamPost);

		// Weekly RAG.
		var factors = await db.Set<RagFactor>().Where(f => f.IsActive).ToListAsync();
		RagStatus[] pattern = [RagStatus.Green, RagStatus.Amber, RagStatus.Green, RagStatus.Red];
		for (var p = 0; p < 4; p++)
		{
			for (var w = 3; w >= 1; w--)
			{
				var overall = pattern[(p + w) % pattern.Length];
				var report = new RagReport
				{
					ProjectId = projects[p].Id, WeekStart = monday.AddDays(-7 * w), ComputedStatus = overall, OverallStatus = overall, AuthorUserId = sofiaUser.Id,
					Summary = "Avance según lo planificado; seguimos de cerca la integración con el proveedor.", Achievements = "Demo aprobada por el cliente.",
					Risks = overall == RagStatus.Green ? null : "Demora en accesos al ambiente de QA.", NextSteps = "Cerrar el sprint y planificar el siguiente.",
					PublishedAt = DateTimeOffset.UtcNow.AddDays(-7 * w + 4),
				};
				foreach (var f in factors)
					report.Items.Add(new RagReportItem { RagFactorId = f.Id, Status = f.Order % 3 == 0 ? overall : RagStatus.Green, Comment = f.Order % 2 == 0 ? "Sin desvíos." : null });
				db.Add(report);
			}
		}
		db.AddRange(
			new OverheadCost { Month = new DateOnly(today.Year, today.Month, 1), Category = "Oficina", Description = "Alquiler y servicios", Amount = 3_200_000 },
			new OverheadCost { Month = new DateOnly(today.Year, today.Month, 1), Category = "Licencias", Description = "Herramientas de desarrollo", Amount = 1_150_000 });

		// Feedback.
		var cycle = new FeedbackCycle { Name = $"Evaluación anual {today.Year}", StartDate = new DateOnly(today.Year, 11, 1), EndDate = new DateOnly(today.Year, 12, 31), Status = FeedbackCycleStatus.Open };
		var review = new FeedbackReview { PersonId = martin.Id, ReviewerPersonId = sofia.Id, Status = FeedbackReviewStatus.Shared, Strengths = "Muy buena comunicación con el cliente.", Improvements = "Documentar las decisiones técnicas.", Goals = "Liderar el módulo de transferencias.", SharedAt = DateTimeOffset.UtcNow.AddDays(-3) };
		cycle.Reviews.Add(review);
		cycle.Reviews.Add(new FeedbackReview { PersonId = people[3].Id, ReviewerPersonId = sofia.Id, Status = FeedbackReviewStatus.InProgress });
		cycle.Reviews.Add(new FeedbackReview { PersonId = people[4].Id, ReviewerPersonId = mateo.Id, Status = FeedbackReviewStatus.Pending });
		db.Add(cycle);

		// HR incidents.
		db.AddRange(
			new HrIncident { SubjectPersonId = people[7].Id, ReporterUserId = sofiaUser.Id, Title = "Llegadas tarde reiteradas a la daily", Description = "Tres veces en las últimas dos semanas.", Category = "Conducta", OccurredOn = today.AddDays(-6), Severity = IncidentSeverity.Low, Status = IncidentStatus.Open },
			new HrIncident { SubjectPersonId = people[9].Id, ReporterUserId = admin.Id, Title = "Conflicto con el cliente en la reunión de avance", Description = "Se pidió mediación de RRHH.", Category = "Clima laboral", OccurredOn = today.AddDays(-15), Severity = IncidentSeverity.Medium, Status = IncidentStatus.InReview, IsConfidential = true },
			new HrIncident { SubjectPersonId = people[5].Id, ReporterUserId = admin.Id, Title = "Equipo dañado en traslado", Description = "Pantalla rota de la notebook asignada.", Category = "Equipamiento", OccurredOn = today.AddDays(-40), Severity = IncidentSeverity.High, Status = IncidentStatus.Resolved, ResolvedAt = DateTimeOffset.UtcNow.AddDays(-30) });

		// Inventory.
		var assets = new List<Asset>();
		(AssetType Type, string Brand, string Model)[] catalog =
		[
			(AssetType.Laptop, "Lenovo", "ThinkPad T14 Gen 4"), (AssetType.Laptop, "Apple", "MacBook Pro 14"), (AssetType.Laptop, "Dell", "Latitude 5440"),
			(AssetType.Monitor, "LG", "27UP850 27\""), (AssetType.Monitor, "Dell", "P2423D 24\""), (AssetType.Phone, "Samsung", "Galaxy A54"),
			(AssetType.Peripheral, "Logitech", "MX Keys"), (AssetType.Laptop, "Lenovo", "ThinkPad E14"), (AssetType.Other, "Jabra", "Evolve2 65"),
		];
		for (var i = 0; i < catalog.Length; i++)
		{
			var status = i switch { 7 => AssetStatus.Repair, 8 => AssetStatus.Available, _ => AssetStatus.Assigned };
			var asset = new Asset { Code = $"BSL-{(i + 1).ToString("000", System.Globalization.CultureInfo.InvariantCulture)}", Type = catalog[i].Type, Brand = catalog[i].Brand, Model = catalog[i].Model, SerialNumber = $"SN{48213 + i * 17}", PurchaseDate = new DateOnly(today.Year - 1, 1 + i, 10), PurchaseCost = 1_200_000 + i * 90_000, Status = status };
			if (status == AssetStatus.Assigned)
				asset.Assignments.Add(new AssetAssignment { PersonId = (i < 2 ? martin : people[i + 2]).Id, From = new DateOnly(today.Year - 1, 2 + i, 1) });
			assets.Add(asset);
		}
		db.AddRange(assets);
		var jira = new SoftwareSubscription { Name = "Jira Software", Vendor = "Atlassian", Seats = 25, Cost = 180_000, BillingPeriod = BillingPeriod.Monthly, StartDate = new DateOnly(today.Year - 1, 1, 1), RenewalDate = today.AddDays(20) };
		jira.Assignments.Add(new SoftwareSubscriptionAssignment { PersonId = martin.Id, From = new DateOnly(today.Year - 1, 1, 1) });
		db.AddRange(jira,
			new SoftwareSubscription { Name = "Figma Professional", Vendor = "Figma", Seats = 4, Cost = 540_000, BillingPeriod = BillingPeriod.Annual, StartDate = new DateOnly(today.Year, 3, 1), RenewalDate = new DateOnly(today.Year + 1, 3, 1) },
			new SoftwareSubscription { Name = "GitHub Copilot", Vendor = "GitHub", Seats = 12, Cost = 210_000, BillingPeriod = BillingPeriod.Monthly, StartDate = new DateOnly(today.Year, 6, 1) });

		// Notifications.
		db.AddRange(
			new Notification { UserId = collaborator.Id, Kind = "absences.decided", Title = "Tu examen fue aprobado", Link = "/absences" },
			new Notification { UserId = collaborator.Id, Kind = "communication.comment", Title = "Sofía Fernández comentó tu publicación", Link = "/wall" },
			new Notification { UserId = collaborator.Id, Kind = "hours.weekRejected", Title = "La semana anterior fue rechazada", Body = "Faltan comentarios en las reuniones.", Link = "/hours", IsRead = true },
			new Notification { UserId = admin.Id, Kind = "absences.requested", Title = "Martín Pérez pidió vacaciones", Link = "/team" },
			new Notification { UserId = admin.Id, Kind = "hours.weekSubmitted", Title = "Hay 8 semanas para aprobar", Link = "/team" });

		await db.SaveChangesAsync();
		return new Ids(projects[0].Id, austral.Id, martin.Id, assets[0].Id, review.Id, connection.Id);
	}

	private static string Ascii(string value) =>
		new string(value.Normalize(System.Text.NormalizationForm.FormD).Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark).ToArray()).ToLowerInvariant();
}
