using MudBlazor;
using Quorum.Contracts.Seguridad;
using Quorum.Web.Servicios;

namespace Quorum.Web.Layout;

/// <summary>Ítem del menú lateral. Se muestra si el usuario tiene alguno de <see cref="Permisos"/> (vacío = cualquier usuario).</summary>
public sealed record ItemMenu(string Clave, string Icono, string Ruta, string[] Permisos, bool Exacto = false)
{
	public IReadOnlyList<ItemMenu> Hijos { get; init; } = [];
}

/// <summary>
/// Menú completo de Quorum (spec: "Menú"). La clave es el texto en Resources/Shell.resx. Un módulo que necesite otra entrada agrega acá su
/// ítem (y su texto en Layout.resx); las rutas ya existen como placeholder en Pages/&lt;Modulo&gt;/.
/// </summary>
public static class Menu
{
	public static readonly IReadOnlyList<IReadOnlyList<ItemMenu>> Grupos =
	[
		[
			new("Inicio", Icons.Material.Outlined.Home, "/", [], Exacto: true),
			new("Muro", Icons.Material.Outlined.Forum, "/muro", []),
			new("MisHoras", Icons.Material.Outlined.Schedule, "/horas", [QuorumPermissions.Horas.Cargar]),
			new("CierreHoras", Icons.Material.Outlined.LockClock, "/horas/cierre", [QuorumPermissions.Horas.CerrarPeriodo]),
			new("ImportarHoras", Icons.Material.Outlined.UploadFile, "/horas/importar", [QuorumPermissions.Horas.Importar]),
			new("Ausencias", Icons.Material.Outlined.BeachAccess, "/ausencias", [QuorumPermissions.Ausencias.Solicitar, QuorumPermissions.Ausencias.Aprobar]),
			new("Proyectos", Icons.Material.Outlined.FolderOpen, "/proyectos", [QuorumPermissions.Proyectos.Ver, QuorumPermissions.Proyectos.Editar, QuorumPermissions.Rag.Ver]),
			new("Equipo", Icons.Material.Outlined.Groups, "/equipo", [QuorumPermissions.Horas.VerEquipo, QuorumPermissions.Horas.Aprobar, QuorumPermissions.Ausencias.Aprobar]),
			new("Reportes", Icons.Material.Outlined.Assessment, "/reportes",
				[QuorumPermissions.Reportes.Horas, QuorumPermissions.Reportes.Costos, QuorumPermissions.Reportes.Rentabilidad, QuorumPermissions.Rag.Ver]),
		],
		[
			new("Personas", Icons.Material.Outlined.Badge, "/personas", [QuorumPermissions.Personas.Ver]),
			new("Clientes", Icons.Material.Outlined.Business, "/clientes", [QuorumPermissions.Clientes.Ver]),
			new("Feedback", Icons.Material.Outlined.RateReview, "/feedback",
				[QuorumPermissions.Feedback.Propio, QuorumPermissions.Feedback.Evaluar, QuorumPermissions.Feedback.Configurar]),
			new("Incidencias", Icons.Material.Outlined.ReportProblem, "/incidencias", [QuorumPermissions.Incidencias.Reportar, QuorumPermissions.Incidencias.Gestionar]),
			new("Inventario", Icons.Material.Outlined.Inventory2, "/inventario", [QuorumPermissions.Inventario.Ver]),
			new("MisEquipos", Icons.Material.Outlined.Laptop, "/inventario/my-equipment", []),
		],
		[
			new("Configuracion", Icons.Material.Outlined.Settings, "/configuracion", [])
			{
				Hijos =
				[
					new("ConfigEmpresa", Icons.Material.Outlined.Apartment, "/configuracion/empresa", [QuorumPermissions.Sistema.Configuracion]),
					new("ConfigUsuarios", Icons.Material.Outlined.ManageAccounts, "/configuracion/usuarios", [QuorumPermissions.Sistema.Usuarios, QuorumPermissions.Sistema.Roles]),
					new("ConfigTableros", Icons.Material.Outlined.ViewKanban, "/configuracion/tableros", [QuorumPermissions.Tableros.Configurar, QuorumPermissions.Tableros.Sincronizar]),
					new("ConfigActividades", Icons.Material.Outlined.Category, "/configuracion/tipos-actividad", [QuorumPermissions.Sistema.Configuracion]),
					new("ConfigAusencias", Icons.Material.Outlined.EventBusy, "/configuracion/tipos-ausencia", [QuorumPermissions.Ausencias.Configurar]),
					new("ConfigFeriados", Icons.Material.Outlined.Celebration, "/configuracion/feriados", [QuorumPermissions.Ausencias.Configurar]),
					new("ConfigCorreo", Icons.Material.Outlined.Email, "/configuracion/correo", [QuorumPermissions.Sistema.Configuracion]),
					new("ConfigRag", Icons.Material.Outlined.Traffic, "/configuracion/rag", [QuorumPermissions.Rag.Configurar]),
					new("ConfigCotizaciones", Icons.Material.Outlined.CurrencyExchange, "/configuracion/cotizaciones", [QuorumPermissions.Sistema.Configuracion]),
					new("ConfigAuditoria", Icons.Material.Outlined.History, "/configuracion/auditoria", [QuorumPermissions.Sistema.Auditoria]),
				],
			},
		],
	];

	public static bool Visible(ItemMenu item, System.Security.Claims.ClaimsPrincipal user) =>
		item.Hijos.Count > 0
			? item.Hijos.Any(h => Visible(h, user))
			: item.Permisos.Length == 0 || user.TieneAlguno(item.Permisos);

	/// <summary>Ruta actual sin query ni fragmento ("/configuracion/usuarios").</summary>
	public static string RutaActual(string baseRelativePath) => "/" + baseRelativePath.Split('?', '#')[0].TrimEnd('/');
}
