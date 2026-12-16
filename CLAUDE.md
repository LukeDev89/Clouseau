# Quorum: convenciones para trabajar en el código

Leer antes `docs/ESPECIFICACION.md` (qué hace cada módulo) y `docs/DISENO-UI.md` (cómo se ve). `README.md` tiene cómo compilar y probar.

## Reglas de la casa

- Todo en español: UI, mensajes, comentarios, nombres de tests (`Un_feriado_nacional_no_es_habil`), commits.
- Nunca usar el guion largo (U+2014) en UI, código, comentarios, docs ni commits.
- .NET 11, paquetes con versión solo en `Directory.Packages.props` (Central Package Management). Bassline.* 1.22.0.
- Fechas `DateOnly`; instantes `DateTimeOffset` en UTC; dinero `decimal(18,2)` (la convención ya está en el DbContext).
- Errores: `QuorumException(code, mensaje, status)`, `NotFoundException`, `ValidationRuleException`; la API los devuelve como
  ProblemDetails con `code` (y `args`). Los códigos viven en `Quorum.Contracts/Errores/ErrorCodes.cs` (sección por módulo) y su texto en
  `Quorum.Web/Resources/Errores.resx` (+ `.en.resx`).
- Listados: `PageQuery` / `PagedResult<T>` y `query.ToPagedResultAsync(...)` (`Quorum.Services.Comun.PagingExtensions`).
- Una sola migración `InitialCreate` mientras no haya producción: si cambia el modelo se borran los tres archivos de
  `src/Quorum.Persistence/Migrations` y se regenera (comando en el README). Los Guid de las entidades los asigna el código (nunca la base).

## Puntos de extensión por módulo

Módulos: Personas, Clientes, Proyectos, Tableros, Horas, Ausencias, Comunicacion, Reportes, Feedback, Incidencias, Inventario. Cada uno
trabaja solo en sus carpetas; nadie edita archivos compartidos salvo para agregar una línea en su sección.

| Capa | Dónde |
| --- | --- |
| Modelo | `src/Quorum.Model/<Modulo>/` (ya están las entidades de la spec). |
| EF | `src/Quorum.Persistence/Configurations/<Modulo>/<Entidad>Configuration.cs`; DbSet opcionales en un parcial `Context/QuorumDbContext.<Modulo>.cs`. |
| Servicios | `src/Quorum.Services/<Modulo>/`; registro en `<Modulo>ServiceCollectionExtensions.AddQuorum<Modulo>()` (Program.cs ya lo llama). Validadores FluentValidation: se registran solos. |
| Contratos | `src/Quorum.Contracts/<Modulo>/I<Modulo>Api.cs` (Refit, `[QuorumApi]`, ya registrado en la web) y DTOs ahí mismo. Permisos: `QuorumPermissions` (no inventar strings). |
| API | `src/Quorum.Api/Controllers/<Modulo>/<Modulo>Controller.cs` (`api/<modulo>`, hereda `QuorumControllerBase`); se pueden sumar controladores en la carpeta. Workers: `AddHostedService` dentro de `AddQuorum<Modulo>` o en la carpeta del módulo. |
| Web | `src/Quorum.Web/Pages/<Modulo>/` (la principal es `Index.razor`), textos en `Resources/<Modulo>.resx` y `.en.resx`. El menú (`Layout/Menu.cs`) ya tiene la ruta y el permiso de cada módulo. |
| Tests | `tests/Quorum.UnitTests/<Modulo>/`, `tests/Quorum.IntegrationTests/<Modulo>/`. |

Componentes que otros ya usan (mantener nombre y ruta): Inicio usa `Horas/MiSemanaInicio`, `Horas/PendientesHorasInicio`,
`Ausencias/PendientesAusenciasInicio`, `Comunicacion/MuroInicio`; Equipo usa `Horas/AprobacionesHoras`, `Ausencias/AprobacionesAusencias`,
`Proyectos/OcupacionEquipo`. Rutas de configuración por módulo: `/configuracion/tableros`, `/configuracion/actividades`,
`/configuracion/tipos-ausencia`, `/configuracion/feriados`, `/configuracion/rag`. Perfil propio: `/perfil` (Personas).

## Seguridad

- API: `[HasPermission(QuorumPermissions.Horas.Aprobar)]` en la acción o el controlador. `ICurrentUser` (UserId, UserName, PersonId, SessionId).
  Para "su gente": `IVisibilityService.GetScopeAsync()` (usuario actual) o `GetScopeForUserAsync(userId)` devuelven `VisibleScope`
  (`All`, `Includes(personId)`, `IncludesInTeam(personId)`, `PersonIds`). No repetir la regla en cada módulo.
- Web: `@attribute [RequierePermiso(QuorumPermissions.X, ...)]` (alcanza con uno) y `user.Tiene(...)` / `user.TieneAlguno(...)`.
- Auditoría: `IAuditLogger.LogAsync(accion, entidad, id, datos)`. Avisos: `INotifier.NotifyAsync(userIds, new NotificationMessage(...))`
  (respeta preferencias y encola el correo). Correo directo: `IMailQueue.EnqueueAsync`.
- Utilidades comunes: `ICalendarioLaboral` / `CalendarioLaboralCalculo` (días hábiles, feriados, ausencias), `CostoHoraCalculo`,
  `IConversorMoneda` / `ConversionMoneda`, `ILookupService` (selectores con visibilidad).

## Web

- Las clases de recursos están en `Quorum.Web.Resources` y chocan con los namespaces de las carpetas de páginas: referenciarlas calificadas,
  `IStringLocalizer<Quorum.Web.Resources.Horas>`. Comunes: `Common`, `Shell`, `Errores`.
- Componentes: `QTabla<TItem>` (paginado del servidor, búsqueda, `RecargarAsync`), `QEncabezado`, `QEstadoVacio`, `QCargando`, `QKpi`,
  `QChipEstado`, `QPildoraFiltro`, `QDrawer`, `QSelectorPersona`, `QSelectorProyecto`, `QEnConstruccion`; diálogos con
  `DialogService.ConfirmarAsync(...)`. Errores de la API: `Snackbar.Show(ex, E)` o `ApiErrors.From(ex, E)`.
- MudMenu con `ActivatorContent`: abrir con el `MenuContext` (`Context="menu"` y `menu.ToggleAsync(e)`).
- Refit en WebAssembly: la web empaqueta los ensamblados net10.0 de Refit (target en `Quorum.Web.csproj`) porque los net11.0 usan runtime
  async y el intérprete de WASM falla con InvalidProgramException.

## Pruebas

- Integración: `[Collection(ApiCollection.Name)]` con `ApiFixture` (una API y una base por corrida). Datos con `TestData`
  (`PersonAsync`, `TeamAsync`, `ProjectAsync`, `UserAsync`, `PersonWithUserAsync`; nombres únicos con `TestData.Unique`). Sesiones con
  `api.LoginAsync(user, TestData.DefaultPassword)` o `api.AdminAsync()`. Base directa con `api.WithDbAsync(db => ...)`. Reloj:
  `api.Clock` (si se adelanta, volverlo atrás). Correo: `api.Mail.Sent`.
- UiE2E: `[Collection(UiCollection.Name)]`, `fixture.NewPageAsync()`; selectores por `data-testid` o `InputId`.
