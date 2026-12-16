using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Quorum.Contracts.Security;
using Quorum.Model.Absences;
using Quorum.Model.Communication;
using Quorum.Model.Reports;
using Quorum.Model.Security;
using Quorum.Model.Settings;
using Quorum.Model.Boards;
using Quorum.Services.Security;

namespace Quorum.Services.Settings;

/// <summary>User administrator initial (sección <c>Seed</c>).</summary>
public sealed class SeedOptions
{
	public const string SectionName = "Seed";

	public string AdminUserName { get; set; } = "admin";
	public string? AdminEmail { get; set; }

	/// <summary>
	/// Contraseña initial del administrator. Only para desarrollo y pruebas (user-secrets, variable de entorno Seed__AdminPassword). Vacía:
	/// se genera una aleatoria y se escribe en <see cref="AdminPasswordFile"/> (y se avisa en el log). Siempre se requires cambiarla al login.
	/// </summary>
	public string? AdminPassword { get; set; }

	/// <summary>Dónde se deja la contraseña generated (por default la carpeta de data del server). La completa la API.</summary>
	public string? AdminPasswordFile { get; set; }
}

/// <summary>Applies las migraciones y siembra lo que necesita una instalación new. Idempotente: se corre en each arranque.</summary>
public interface IDatabaseInitializer
{
	Task InitializeAsync(CancellationToken cancellationToken = default);
}

public sealed class DatabaseInitializer(QuorumDbContext db, IOptions<SeedOptions> seedOptions, ILogger<DatabaseInitializer> logger) : IDatabaseInitializer
{
	private readonly SeedOptions _seed = seedOptions.Value;

	public async Task InitializeAsync(CancellationToken cancellationToken = default)
	{
		await db.Database.MigrateAsync(cancellationToken);
		await SeedCompanyAsync(cancellationToken);
		await SyncFactoryRolesAsync(cancellationToken);
		await SeedActivityTypesAsync(cancellationToken);
		await SeedAbsenceTypesAsync(cancellationToken);
		await SeedHolidaysAsync(cancellationToken);
		await SeedRagFactorsAsync(cancellationToken);
		await SeedChannelsAsync(cancellationToken);
		await SeedAdminAsync(cancellationToken);
	}

	private async Task SeedCompanyAsync(CancellationToken cancellationToken)
	{
		if (await db.Set<CompanyProfile>().AnyAsync(cancellationToken))
			return;
		db.Set<CompanyProfile>().Add(new CompanyProfile());
		await db.SaveChangesAsync(cancellationToken);
	}

	/// <summary>
	/// Los roles de fábrica quedan exactamente with los permissions de <see cref="QuorumPermissions.RoleMatrix"/>: se agregan los que faltan y se
	/// quitan los que sobran. Los roles creados por el administrator no se tocan.
	/// </summary>
	internal async Task SyncFactoryRolesAsync(CancellationToken cancellationToken)
	{
		foreach (var (name, permissions) in QuorumPermissions.RoleMatrix)
		{
			var role = await db.Set<Role>().Include(r => r.Permissions).FirstOrDefaultAsync(r => r.Name == name, cancellationToken);
			if (role is null)
			{
				role = new Role { Name = name, Description = FactoryDescription(name) };
				db.Set<Role>().Add(role);
			}
			role.IsSystem = true;
			role.Permissions.RemoveAll(p => !permissions.Contains(p.Permission));
			foreach (var p in permissions.Where(p => role.Permissions.All(x => x.Permission != p)))
				role.Permissions.Add(new RolePermission { Permission = p });
		}
		await db.SaveChangesAsync(cancellationToken);
	}

	private static string FactoryDescription(string role) => role switch
	{
		QuorumPermissions.Roles.Administrator => "Acceso completo, incluida la configuración del sistema.",
		QuorumPermissions.Roles.ProjectManager => "Proyectos que gestiona y su gente: aprobaciones, RAG y reportes de horas.",
		QuorumPermissions.Roles.HumanResources => "Personas, ausencias, feedback, incidencias e inventario.",
		QuorumPermissions.Roles.Finance => "Costos, tarifas, contratos y reportes de rentabilidad.",
		_ => "Lo propio: carga de horas, ausencias, muro y feedback.",
	};

	private async Task SeedActivityTypesAsync(CancellationToken cancellationToken)
	{
		if (await db.Set<ActivityType>().AnyAsync(cancellationToken))
			return;
		db.Set<ActivityType>().AddRange(
			new ActivityType { Name = "Desarrollo", IsBillableDefault = true, Color = "#2563eb" },
			new ActivityType { Name = "Reunión", RequiresComment = true, IsBillableDefault = true, Color = "#8b5cf6" },
			new ActivityType { Name = "Soporte", IsBillableDefault = true, Color = "#0288d1" },
			new ActivityType { Name = "Capacitación", IsBillableDefault = false, Color = "#10B981" },
			new ActivityType { Name = "Gestión", IsBillableDefault = false, Color = "#6b7280" });
		await db.SaveChangesAsync(cancellationToken);
	}

	private async Task SeedAbsenceTypesAsync(CancellationToken cancellationToken)
	{
		if (await db.Set<AbsenceType>().AnyAsync(cancellationToken))
			return;
		db.Set<AbsenceType>().AddRange(
			new AbsenceType
			{
				Name = "Vacaciones", IsPaid = true, AnnualAllowanceDays = 14, AllowanceStartsMonth = 5, CountsWorkingDaysOnly = false, Color = "#2563eb",
				HelperMessage = "14 días corridos por año (más según antigüedad). Pedilas con anticipación.",
			},
			new AbsenceType
			{
				Name = "Enfermedad", IsPaid = true, RequiresAttachment = true, AllowPastDates = true, CountsWorkingDaysOnly = true, Color = "#EF4444",
				HelperMessage = "Adjuntá el certificado médico.",
			},
			new AbsenceType
			{
				Name = "Examen", IsPaid = true, MaxConsecutiveDays = 2, MaxDaysPerYear = 10, CountsWorkingDaysOnly = false, Color = "#F59E0B",
				HelperMessage = "Hasta 2 días corridos por examen y 10 por año. Adjuntá la constancia.",
			},
			new AbsenceType { Name = "Mudanza", IsPaid = true, MaxConsecutiveDays = 1, MaxDaysPerYear = 1, Color = "#0288d1" },
			new AbsenceType { Name = "Casamiento", IsPaid = true, MaxConsecutiveDays = 10, CountsWorkingDaysOnly = false, Color = "#ec4899", HelperMessage = "10 días corridos." },
			new AbsenceType { Name = "Día de estudio", IsPaid = true, AllowHalfDay = true, Color = "#10B981" },
			new AbsenceType { Name = "Licencia sin goce", IsPaid = false, Color = "#6b7280", HelperMessage = "Sin goce de sueldo: requiere aprobación de RRHH." });
		await db.SaveChangesAsync(cancellationToken);
	}

	/// <summary>Holidays nationalHolidays de Argentina (los trasladables ya movidos según la Ley 27.399; puentes turísticos de 2026 por decreto).</summary>
	internal static readonly IReadOnlyList<(DateOnly Date, string Name)> ArgentinaHolidays =
	[
		(new(2026, 1, 1), "Año Nuevo"),
		(new(2026, 2, 16), "Carnaval"),
		(new(2026, 2, 17), "Carnaval"),
		(new(2026, 3, 23), "Feriado puente turístico"),
		(new(2026, 3, 24), "Día Nacional de la Memoria por la Verdad y la Justicia"),
		(new(2026, 4, 2), "Día del Veterano y de los Caídos en la Guerra de Malvinas"),
		(new(2026, 4, 3), "Viernes Santo"),
		(new(2026, 5, 1), "Día del Trabajador"),
		(new(2026, 5, 25), "Día de la Revolución de Mayo"),
		(new(2026, 6, 15), "Paso a la Inmortalidad del General Martín Miguel de Güemes"),
		(new(2026, 6, 20), "Paso a la Inmortalidad del General Manuel Belgrano"),
		(new(2026, 7, 9), "Día de la Independencia"),
		(new(2026, 7, 10), "Feriado puente turístico"),
		(new(2026, 8, 17), "Paso a la Inmortalidad del General José de San Martín"),
		(new(2026, 10, 12), "Día del Respeto a la Diversidad Cultural"),
		(new(2026, 11, 23), "Día de la Soberanía Nacional"),
		(new(2026, 12, 7), "Feriado puente turístico"),
		(new(2026, 12, 8), "Inmaculada Concepción de María"),
		(new(2026, 12, 25), "Navidad"),
		(new(2027, 1, 1), "Año Nuevo"),
		(new(2027, 2, 8), "Carnaval"),
		(new(2027, 2, 9), "Carnaval"),
		(new(2027, 3, 24), "Día Nacional de la Memoria por la Verdad y la Justicia"),
		(new(2027, 3, 26), "Viernes Santo"),
		(new(2027, 4, 2), "Día del Veterano y de los Caídos en la Guerra de Malvinas"),
		(new(2027, 5, 1), "Día del Trabajador"),
		(new(2027, 5, 25), "Día de la Revolución de Mayo"),
		(new(2027, 6, 20), "Paso a la Inmortalidad del General Manuel Belgrano"),
		(new(2027, 6, 21), "Paso a la Inmortalidad del General Martín Miguel de Güemes"),
		(new(2027, 7, 9), "Día de la Independencia"),
		(new(2027, 8, 16), "Paso a la Inmortalidad del General José de San Martín"),
		(new(2027, 10, 11), "Día del Respeto a la Diversidad Cultural"),
		(new(2027, 11, 20), "Día de la Soberanía Nacional"),
		(new(2027, 12, 8), "Inmaculada Concepción de María"),
		(new(2027, 12, 25), "Navidad"),
	];

	private async Task SeedHolidaysAsync(CancellationToken cancellationToken)
	{
		var existing = (await db.Set<Holiday>().Where(h => h.Province == null).Select(h => h.Date).ToListAsync(cancellationToken)).ToHashSet();
		// Por año: si el administrator ya cargó (o borró) holidays de un año, ese año no se vuelve a sembrar.
		var seededYears = existing.Select(d => d.Year).ToHashSet();
		var missing = ArgentinaHolidays.Where(h => !seededYears.Contains(h.Date.Year)).ToList();
		if (missing.Count == 0)
			return;
		db.Set<Holiday>().AddRange(missing.Select(h => new Holiday { Date = h.Date, Name = h.Name }));
		await db.SaveChangesAsync(cancellationToken);
	}

	private async Task SeedRagFactorsAsync(CancellationToken cancellationToken)
	{
		if (await db.Set<RagFactor>().AnyAsync(cancellationToken))
			return;
		// Thresholds en points porcentuales (salvo OverdueItems, en count de items).
		db.Set<RagFactor>().AddRange(
			Auto(1, "Desvío de horas", RagMetric.HoursDeviation, 10, 25, "Horas imputadas sobre presupuestadas a la fecha contra el avance real (items Done por estimación)."),
			Auto(2, "Consumo del contrato", RagMetric.ContractConsumption, 10, 25, "Horas del mes sobre las horas del contrato contra el porcentaje del mes transcurrido."),
			Auto(3, "Avance del sprint", RagMetric.SprintProgress, -15, -30, "Porcentaje de estimación Done en el sprint contra el porcentaje de tiempo transcurrido."),
			Auto(4, "Margen", RagMetric.Margin, 20, 10, "Margen porcentual acumulado del proyecto."),
			Auto(5, "Items vencidos", RagMetric.OverdueItems, 1, 5, "Items abiertos con el sprint vencido."),
			Manual(6, "Satisfacción del cliente", "Percepción del cliente sobre el servicio."),
			Manual(7, "Equipo", "Clima, rotación y disponibilidad del equipo."),
			Manual(8, "Riesgos", "Riesgos abiertos y su mitigación."));
		await db.SaveChangesAsync(cancellationToken);

		static RagFactor Auto(int order, string name, RagMetric metric, decimal amber, decimal red, string description) => new()
		{
			Name = name, Kind = RagFactorKind.Automatic, MetricCode = metric, AmberThreshold = amber, RedThreshold = red, Weight = 1, Order = order, Description = description,
		};

		static RagFactor Manual(int order, string name, string description) => new()
		{
			Name = name, Kind = RagFactorKind.Manual, Weight = 1, Order = order, Description = description,
		};
	}

	private async Task SeedChannelsAsync(CancellationToken cancellationToken)
	{
		if (!await db.Set<Channel>().AnyAsync(c => c.Kind == ChannelKind.General, cancellationToken))
			db.Set<Channel>().Add(new Channel { Kind = ChannelKind.General, Name = "General" });
		if (!await db.Set<Channel>().AnyAsync(c => c.Kind == ChannelKind.Announcements, cancellationToken))
			db.Set<Channel>().Add(new Channel { Kind = ChannelKind.Announcements, Name = "Anuncios" });
		await db.SaveChangesAsync(cancellationToken);
	}

	private async Task SeedAdminAsync(CancellationToken cancellationToken)
	{
		var hasAdmin = await db.Set<User>().AnyAsync(u => u.UserRoles.Any(r => r.Role.Name == QuorumPermissions.Roles.Administrator), cancellationToken);
		if (hasAdmin)
			return;
		var adminRole = await db.Set<Role>().FirstAsync(r => r.Name == QuorumPermissions.Roles.Administrator, cancellationToken);
		var userName = string.IsNullOrWhiteSpace(_seed.AdminUserName) ? "admin" : _seed.AdminUserName.Trim();
		var user = await db.Set<User>().FirstOrDefaultAsync(u => u.UserName == userName, cancellationToken);
		var generated = string.IsNullOrWhiteSpace(_seed.AdminPassword);
		var password = generated ? PasswordPolicy.Generate(16) : _seed.AdminPassword!;
		if (user is null)
		{
			user = new User { UserName = userName, DisplayName = "Administrador", Email = _seed.AdminEmail };
			db.Set<User>().Add(user);
		}
		user.IsActive = true;
		user.PasswordHash = PasswordHasher.Hash(password);
		user.MustChangePassword = true;
		user.UserRoles.Add(new UserRole { RoleId = adminRole.Id });
		await db.SaveChangesAsync(cancellationToken);

		if (generated)
		{
			var file = _seed.AdminPasswordFile ?? Path.Combine(AppContext.BaseDirectory, "initial-admin.txt");
			Directory.CreateDirectory(Path.GetDirectoryName(file)!);
			await File.WriteAllTextAsync(file,
				$"Usuario: {userName}{Environment.NewLine}Contraseña inicial: {password}{Environment.NewLine}Quorum la pide cambiar en el primer ingreso. Borrá este archivo después de entrar.{Environment.NewLine}",
				cancellationToken);
			logger.LogWarning("Se creó el usuario administrador inicial {UserName}; la contraseña inicial está en {File}", userName, file);
		}
		else
		{
			logger.LogInformation("Se creó el usuario administrador inicial {UserName} con la contraseña de la configuración", userName);
		}
	}
}
