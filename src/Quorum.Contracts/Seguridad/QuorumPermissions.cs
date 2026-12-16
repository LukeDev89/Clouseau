namespace Quorum.Contracts.Seguridad;

/// <summary>
/// Permisos de Quorum (código <c>Modulo.Accion</c>). Viajan en el JWT (claim <see cref="ClaimType"/>) y en la respuesta del login; la API los
/// exige por endpoint con [HasPermission] y la web oculta menús y botones con el mismo permiso. La semilla sincroniza los roles de fábrica con
/// <see cref="RoleMatrix"/>: es la única fuente de verdad de qué puede hacer cada rol de fábrica.
/// </summary>
public static class QuorumPermissions
{
	public const string ClaimType = "permission";

	public static class Personas
	{
		public const string Ver = "Personas.Ver";
		public const string Editar = "Personas.Editar";
		public const string VerCostos = "Personas.VerCostos";
		public const string EditarCostos = "Personas.EditarCostos";
	}

	public static class Clientes
	{
		public const string Ver = "Clientes.Ver";
		public const string Editar = "Clientes.Editar";
	}

	public static class Contratos
	{
		public const string Editar = "Contratos.Editar";
	}

	public static class Proyectos
	{
		public const string Ver = "Proyectos.Ver";
		public const string Editar = "Proyectos.Editar";
		public const string Asignar = "Proyectos.Asignar";
		/// <summary>Ve todos los proyectos (no solo los que gestiona o en los que está asignado).</summary>
		public const string VerTodos = "Proyectos.VerTodos";
	}

	public static class Tableros
	{
		public const string Configurar = "Tableros.Configurar";
		public const string Sincronizar = "Tableros.Sincronizar";
	}

	public static class Horas
	{
		public const string Cargar = "Horas.Cargar";
		public const string VerEquipo = "Horas.VerEquipo";
		public const string Aprobar = "Horas.Aprobar";
		public const string CerrarPeriodo = "Horas.CerrarPeriodo";
		public const string Importar = "Horas.Importar";
	}

	public static class Ausencias
	{
		public const string Solicitar = "Ausencias.Solicitar";
		public const string Aprobar = "Ausencias.Aprobar";
		public const string Configurar = "Ausencias.Configurar";
	}

	public static class Muro
	{
		public const string Publicar = "Muro.Publicar";
		public const string Anunciar = "Muro.Anunciar";
		public const string Moderar = "Muro.Moderar";
	}

	public static class Rag
	{
		public const string Ver = "Rag.Ver";
		public const string Editar = "Rag.Editar";
		public const string Configurar = "Rag.Configurar";
	}

	public static class Reportes
	{
		public const string Horas = "Reportes.Horas";
		public const string Costos = "Reportes.Costos";
		public const string Rentabilidad = "Reportes.Rentabilidad";
	}

	public static class Feedback
	{
		public const string Propio = "Feedback.Propio";
		public const string Evaluar = "Feedback.Evaluar";
		public const string Configurar = "Feedback.Configurar";
	}

	public static class Incidencias
	{
		public const string Reportar = "Incidencias.Reportar";
		public const string Gestionar = "Incidencias.Gestionar";
	}

	public static class Inventario
	{
		public const string Ver = "Inventario.Ver";
		public const string Editar = "Inventario.Editar";
	}

	public static class Sistema
	{
		public const string Usuarios = "Sistema.Usuarios";
		public const string Roles = "Sistema.Roles";
		public const string Configuracion = "Sistema.Configuracion";
		public const string Auditoria = "Sistema.Auditoria";
	}

	/// <summary>Grupos de permisos en el orden en que se muestran en la pantalla de roles.</summary>
	public static readonly IReadOnlyList<(string Module, IReadOnlyList<string> Permissions)> Groups =
	[
		("Personas", [Personas.Ver, Personas.Editar, Personas.VerCostos, Personas.EditarCostos]),
		("Clientes", [Clientes.Ver, Clientes.Editar, Contratos.Editar]),
		("Proyectos", [Proyectos.Ver, Proyectos.Editar, Proyectos.Asignar, Proyectos.VerTodos]),
		("Tableros", [Tableros.Configurar, Tableros.Sincronizar]),
		("Horas", [Horas.Cargar, Horas.VerEquipo, Horas.Aprobar, Horas.CerrarPeriodo, Horas.Importar]),
		("Ausencias", [Ausencias.Solicitar, Ausencias.Aprobar, Ausencias.Configurar]),
		("Muro", [Muro.Publicar, Muro.Anunciar, Muro.Moderar]),
		("Rag", [Rag.Ver, Rag.Editar, Rag.Configurar]),
		("Reportes", [Reportes.Horas, Reportes.Costos, Reportes.Rentabilidad]),
		("Feedback", [Feedback.Propio, Feedback.Evaluar, Feedback.Configurar]),
		("Incidencias", [Incidencias.Reportar, Incidencias.Gestionar]),
		("Inventario", [Inventario.Ver, Inventario.Editar]),
		("Sistema", [Sistema.Usuarios, Sistema.Roles, Sistema.Configuracion, Sistema.Auditoria]),
	];

	/// <summary>Todos los permisos existentes.</summary>
	public static IReadOnlyList<string> All { get; } = Groups.SelectMany(g => g.Permissions).ToArray();

	public static bool Exists(string? permission) => permission is not null && All.Contains(permission, StringComparer.Ordinal);

	/// <summary>Nombres de los roles de fábrica.</summary>
	public static class Roles
	{
		public const string Administrador = "Administrador";
		public const string GestorDeProyectos = "Gestor de proyectos";
		public const string Rrhh = "RRHH";
		public const string Finanzas = "Finanzas";
		public const string Colaborador = "Colaborador";

		public static IReadOnlyList<string> Factory { get; } = [Administrador, GestorDeProyectos, Rrhh, Finanzas, Colaborador];
	}

	/// <summary>Lo propio + muro: lo que tiene cualquier persona de la empresa.</summary>
	private static readonly string[] Colaborador =
	[
		Horas.Cargar, Ausencias.Solicitar, Muro.Publicar, Feedback.Propio, Incidencias.Reportar,
	];

	/// <summary>
	/// Permisos de cada rol de fábrica. Administrador: la lista completa. El resto parte de Colaborador y suma lo de su área. La visibilidad sobre la gente
	/// (a quién ve un gestor) no depende del rol: la resuelve IVisibilityService con la cadena de ManagerId, los equipos y los proyectos.
	/// </summary>
	public static IReadOnlyDictionary<string, IReadOnlySet<string>> RoleMatrix { get; } = new Dictionary<string, IReadOnlySet<string>>(StringComparer.OrdinalIgnoreCase)
	{
		[Roles.Administrador] = All.ToHashSet(StringComparer.Ordinal),
		[Roles.GestorDeProyectos] = Colaborador.Concat(
		[
			Personas.Ver, Clientes.Ver, Proyectos.Ver, Proyectos.Editar, Proyectos.Asignar, Tableros.Sincronizar,
			Horas.VerEquipo, Horas.Aprobar, Ausencias.Aprobar, Rag.Ver, Rag.Editar, Reportes.Horas, Feedback.Evaluar,
		]).ToHashSet(StringComparer.Ordinal),
		[Roles.Rrhh] = Colaborador.Concat(
		[
			Personas.Ver, Personas.Editar, Horas.VerEquipo, Ausencias.Aprobar, Ausencias.Configurar, Muro.Anunciar,
			Feedback.Evaluar, Feedback.Configurar, Incidencias.Gestionar, Inventario.Ver, Inventario.Editar, Reportes.Horas,
		]).ToHashSet(StringComparer.Ordinal),
		[Roles.Finanzas] = Colaborador.Concat(
		[
			Personas.Ver, Personas.VerCostos, Personas.EditarCostos, Clientes.Ver, Clientes.Editar, Contratos.Editar, Proyectos.Ver, Proyectos.VerTodos,
			Horas.CerrarPeriodo, Rag.Ver, Reportes.Horas, Reportes.Costos, Reportes.Rentabilidad, Inventario.Ver,
		]).ToHashSet(StringComparer.Ordinal),
		[Roles.Colaborador] = Colaborador.ToHashSet(StringComparer.Ordinal),
	};

	public static bool IsAdministratorRole(string? role) => string.Equals(role, Roles.Administrador, StringComparison.OrdinalIgnoreCase);
}
