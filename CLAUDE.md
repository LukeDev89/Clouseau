# Quorum: convenciones para trabajar en el código

Leer antes `docs/ESPECIFICACION.md` (qué hace cada módulo) y `docs/DISENO-UI.md` (cómo se ve). `README.md` tiene cómo compilar y probar.

## Reglas de la casa

- Código en inglés: namespaces, carpetas, archivos, clases, métodos, variables, rutas de la API y de la web, permisos, códigos de error,
  claves de recursos, `data-testid`, comentarios, mensajes de log y nombres de tests (`A_national_holiday_is_not_a_working_day`).
- UI en español por recursos: los textos viven en `Resources/<Modulo>.resx` (español, es-AR) y `.en.resx` (inglés). Los datos semilla
  visibles y los textos que ve el usuario (correos, avisos, PDF, Excel) quedan en español. Commits en español.
- Nunca usar el guion largo (U+2014) en UI, código, comentarios, docs ni commits.
- .NET 11, paquetes con versión solo en `Directory.Packages.props` (Central Package Management). Bassline.* 1.24.5.
- Fechas `DateOnly`; instantes `DateTimeOffset` en UTC; dinero `decimal(18,2)` (la convención ya está en el DbContext).
- Errores: `QuorumException(code, status, args)`, `NotFoundException(code)`, `ValidationRuleException(code, args)`, sin texto libre; la API
  los devuelve como ProblemDetails con `code`, `args` y `detail` en el idioma del pedido (Accept-Language; la web lo manda con el idioma elegido).
  Los códigos viven en `Quorum.Contracts/Errors/ErrorCodes.<Modulo>.cs` (parcial por módulo) y su texto en
  `Quorum.Contracts/Resources/ErrorMessages.resx` (+ `.en.resx`), compartido por la API (`ErrorTexts.Format`) y la web (`IStringLocalizer<ErrorMessages>`).
  Validadores: `.WithError(ErrorCodes.Input.X, args)` (nunca `WithMessage` con texto). Ningún texto visible de error en C#: todo por resx.
- Listados: `PageQuery` / `PagedResult<T>` y `query.ToPagedResultAsync(...)` (`Quorum.Services.Common.PagingExtensions`).
- Una sola migración `InitialCreate` mientras no haya producción: si cambia el modelo se borran los tres archivos de
  `src/Quorum.Persistence/Migrations` y se regenera (comando en el README). Los Guid de las entidades los asigna el código (nunca la base).

## Puntos de extensión por módulo

Módulos: People, Clients, Projects, Boards, TimeTracking, Absences, Communication, Reports, Feedback, Incidents, Inventory (más Settings y Security). Cada uno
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

Componentes que otros ya usan (mantener nombre y ruta): Inicio usa `TimeTracking/MyWeekHome`, `TimeTracking/PendingHoursHome`,
`Absences/PendingAbsencesHome`, `Communication/WallHome`; Equipo (`/team`) usa `TimeTracking/HourApprovals`, `Absences/AbsenceApprovals`,
`Projects/TeamOccupancy`. Rutas principales: `/hours`, `/absences`, `/wall`, `/projects`, `/people`, `/clients`, `/reports`, `/feedback`,
`/incidents`, `/inventory`. Configuración por módulo: `/settings/boards`, `/settings/activity-types`, `/settings/absence-types`,
`/settings/holidays`, `/settings/rag`. Perfil propio: `/profile` (People).

## Seguridad

- API: `[HasPermission(QuorumPermissions.TimeTracking.Approve)]` en la acción o el controlador. `ICurrentUser` (UserId, UserName, PersonId, SessionId).
  Para "su gente": `IVisibilityService.GetScopeAsync()` (usuario actual) o `GetScopeForUserAsync(userId)` devuelven `VisibleScope`
  (`All`, `Includes(personId)`, `IncludesInTeam(personId)`, `PersonIds`). No repetir la regla en cada módulo.
- Web: `@attribute [RequirePermission(QuorumPermissions.X, ...)]` (alcanza con uno) y `user.Has(...)` / `user.HasAny(...)`.
- Roles de fábrica: la clave es inglesa (`Administrator`, `ProjectManager`, `HumanResources`, `Finance`, `Collaborator`) y la web
  muestra el nombre en español con la clave `Role_<clave>` de `Settings.resx`.
- Auditoría: `IAuditLogger.LogAsync(accion, entidad, id, datos)`. Avisos: `INotifier.NotifyAsync(userIds, new NotificationMessage(...))`
  (respeta preferencias y encola el correo). Correo directo: `IMailQueue.EnqueueAsync`.
- Utilidades comunes: `IWorkCalendar` / `WorkCalendarCalculation` (días hábiles, feriados, ausencias),
  `IHourlyCost` / `HourlyCostCalculation`, `ICurrencyConverter` / `CurrencyConversion`, `IExternalHoursPublisher`, `ILookupService` (selectores con visibilidad).

## Web

- Las clases de recursos están en `Quorum.Web.Resources` y chocan con los namespaces de las carpetas de páginas: referenciarlas calificadas,
  `IStringLocalizer<Quorum.Web.Resources.TimeTracking>`. Comunes: `Common`, `Shell` y `ErrorMessages` (de `Quorum.Contracts.Resources`).
- Layout: toda página es `<QPageHeader ...>` + `<QPageShell>` con `QSection`, `QToolbar`, `QFormLayout`, `QDataTable`, `QStatGrid`
  (guía en docs/DISENO-UI.md, "Componentes de layout"; sin `style=` de márgenes ni fuentes, lo controla `Web/LayoutRulesTests`).
- Componentes: `QTable<TItem>` (paginado del servidor, búsqueda, `ReloadAsync`), `QDataTable<TItem>` (datos en memoria), `QPageHeader`, `QEmptyState`, `QLoading`, `QKpi`,
  `QStatusChip`, `QFilterPill`, `QDrawer`, `QPersonPicker`, `QProjectPicker`, `QUnderConstruction`; diálogos con
  `DialogService.ConfirmAsync(...)` (`QConfirmDialog`). Errores de la API: `Snackbar.Show(ex, E)` o `ApiErrors.From(ex, E)`.
- MudMenu con `ActivatorContent`: abrir con el `MenuContext` (`Context="menu"` y `menu.ToggleAsync(e)`).
- Refit en WebAssembly: la web empaqueta los ensamblados net10.0 de Refit (target en `Quorum.Web.csproj`) porque los net11.0 usan runtime
  async y el intérprete de WASM falla con InvalidProgramException. El target borra además los `.wasm` de Refit en `obj/.../webcil` para que
  se conviertan de nuevo en cada compilación (si no, un webcil viejo del net11.0 rompe el login en Debug).
- Cultura: español con formato es-AR (coma decimal, dd/MM/yyyy) por defecto e inglés en-US (`LocalizationState`). Formatear siempre
  con `CultureInfo.CurrentCulture`; las horas se escriben con coma o punto (`HoursFormat.TryParse`).

## Pruebas

- Integración: `[Collection(ApiCollection.Name)]` con `ApiFixture` (una API y una base por corrida). Datos con `TestData`
  (`PersonAsync`, `TeamAsync`, `ProjectAsync`, `UserAsync`, `PersonWithUserAsync`; nombres únicos con `TestData.Unique`). Sesiones con
  `api.LoginAsync(user, TestData.DefaultPassword)` o `api.AdminAsync()`. Base directa con `api.WithDbAsync(db => ...)`. Reloj:
  `api.Clock` (si se adelanta, volverlo atrás). Correo: `api.Mail.Sent`.
- UiE2E: `[Collection(UiCollection.Name)]`, `fixture.NewPageAsync()`; selectores por `data-testid` o `InputId`. `DevelopmentRunTests`
  levanta la API como Visual Studio (`dotnet run` en Debug, Development, salto de licencia del SDK, web del build de Debug).
- Licencia real del servidor (sin salto): `new QuorumApiFactory(cs) { License = await ServerLicenseEnvironment.CreateAsync() }` (Bassline
  falso de `Quorum.Testing`) y `api.ActivateServerAsync()`, `api.BreakServerLicenseAsync(ServerLicenseCase.X)`,
  `api.RestoreServerLicenseAsync()`. Ejemplos: `Security/ServerLicenseTests` (integración) y `Shell/ServerLicenseUiTests` con
  `LicenseUiFixture` (UiE2E; el navegador toma su asiento con la clave y el vigía del SDK corre cada 3 s).
  Lo que deja el instalador (clave aprovisionada, `server.blic`): `license.ProvisionKey(key)` y `license.WriteServerOfflineLicense(...)`,
  ejemplos en `Security/ServerLicenseProvisioningTests`.

## Bassline

- Integrar Bassline = paquetes del SDK + la identidad en código (`src/Quorum.Contracts/QuorumBassline.cs`) + registro en los `Program.cs`
  (ver `docs/INTEGRACION-BASSLINE.md`). Nada propio de licencias, puestos ni contacto con Bassline, y el AppId en un solo lugar: lo controla
  `Architecture/BasslineIntegrationRuleTests`. `bassline.json` solo precarga el formulario de la app en el portal de creadores: la app no lo lee.
- Carpeta de datos del servidor: `BasslineServerLicenseOptions.DefaultDataFolder(QuorumBassline.AppId)` (la del SDK, `%ProgramData%\Bassline\ServerData\<appId>`, o
  `BASSLINE_SERVER_DATA_DIR`). Migraciones con `MigrateBasslineDatabaseAsync` (`Bassline.Database`).
