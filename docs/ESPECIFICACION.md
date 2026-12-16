# Quorum: especificación base (fuente de verdad para todos los agentes)

Quorum reemplaza a Clouseau. Producto Bassline ENLATADO por empresa (como Tecton), pero SOLO WEB: Quorum.Api sirve también el cliente Blazor WebAssembly (UseBlazorFrameworkFiles + MapFallbackToFile), un solo instalador de servidor. NO es multi-tenant: no existe "Organización" ni "Tenant" en el modelo. Una instalación = una empresa.

Qué hace: carga de horas cómoda sobre tareas traídas de Azure DevOps / Jira (tokens de acceso) o internas; aprobación y cierre de horas; ausencias; muro tipo foro (general, por equipo, por proyecto, anuncios) con comentarios, menciones, reacciones y notificaciones; RAG semanal por proyecto; costos operativos, rentabilidad, ocupación; planilla de servicio para el cliente; feedback de desempeño, incidencias a RRHH e inventario.

Reglas de la casa: todo en español (UI, mensajes, nombres de tests); nunca usar el guion largo (U+2014) en UI, código, commits ni documentación. .NET 11 (net11.0), paquetes Microsoft 11.0.1, Central Package Management. Bassline.* 1.22.0 desde el feed local ../Bassline/ops/nuget (NuGet.config igual al de E:\Desarrollo\Github\Tecton\NuGet.config).

## Solución (E:\Desarrollo\Github\Clouseau, archivo Quorum.slnx)
- src/Quorum.Model: entidades, enums, value objects. Sin dependencias de EF.
- src/Quorum.Persistence: QuorumDbContext (Npgsql), configuraciones IEntityTypeConfiguration (una por entidad, en carpetas por módulo), migraciones, DesignTimeDbContextFactory. ApplyConfigurationsFromAssembly. Sin propiedades DbSet obligatorias: usar Set<T>() o DbSet en partial classes por módulo para evitar conflictos.
- src/Quorum.Services: lógica de negocio por módulo (carpetas Personas, Clientes, Proyectos, Tableros, Horas, Ausencias, Comunicacion, Reportes, Feedback, Incidencias, Inventario, Sistema, Seguridad). Cada módulo expone `IServiceCollection AddQuorum<Modulo>(this IServiceCollection)` en su carpeta.
- src/Quorum.Contracts: DTOs/requests/responses + interfaces Refit (I<Modulo>Api) + QuorumPermissions + códigos de error. Compartido por Api y Web.
- src/Quorum.Api: controllers por módulo (Controllers/<Modulo>/), Program.cs, licencia de servidor, auth, hosting de la WASM, SignalR hub de notificaciones (/hubs/notificaciones), workers (sync de tableros, recordatorios, cotizaciones).
- src/Quorum.Web: Blazor WebAssembly + MudBlazor con el sistema visual de docs/DISENO-UI.md. Páginas en Pages/<Modulo>/. Recursos resx por módulo (es neutro + en).
- tests/Quorum.Testing (QuorumApiFactory, Postgres con Testcontainers, FakeBassline, TestClock), tests/Quorum.UnitTests, tests/Quorum.IntegrationTests, tests/Quorum.UiE2E (Playwright). xUnit. Nombres de test en español con guiones bajos (Una_semana_enviada_no_se_puede_editar).

Arquitectura backend: Controllers -> Services -> QuorumDbContext (sin repositorio genérico obligatorio; EF directo en services está bien). FluentValidation para requests. Respuestas: DTOs directos + ProblemDetails con `code` estable para errores (códigos en Quorum.Contracts/Errors). Paginación: PagedResult<T>(Items, Total, Page, PageSize). Auditoría con interceptor (CreatedAt/By, UpdatedAt/By) + AuditLog de acciones sensibles. Tiempo vía TimeProvider (inyectable en tests). Fechas: DateOnly para días, DateTimeOffset UTC para instantes. Dinero: decimal(18,2) + Currency (string ISO "ARS"/"USD").

Licencia y seguridad (copiar el patrón de Tecton: Tecton.Api/Program.cs, Licensing/*, Controllers/LicenseController.cs, AuthController.cs, Infrastructure/PermissionAuthorization.cs, Services/Security/DatabaseInitializerService.cs):
- AppId "Quorum-v1.0", ProductName "Quorum", StorageKey "Quorum". AddBasslineServerLicense (servidor), UseBasslineServerLicense antes de UseAuthentication, MapBasslineLicenseStatusEndpoints. JWT propio con clave autogenerada (EnsureJwtSecret como Tecton). Login propio contra tabla Users (hash con el helper de Bassline.Security o PBKDF2/BCrypt como Tecton). Permisos `Modulo.Accion` como claims; [HasPermission]. Roles de fábrica sincronizados al arrancar.
- Web: AddBasslineBlazorWasm con auth.Topology = LicenseTopology.DelegatedClient y DelegatedApiBaseUrl = origen propio (la API sirve la web). Un puesto = un navegador vinculado. (El soporte del SDK para DelegatedClient en navegador lo está agregando otro agente en Bassline; usar la API pública documentada en Bassline.AuthSDK.)
- Correo: Bassline.Mail (AddBasslineMail + IBasslineMailSender) con el SMTP/Microsoft 365 del cliente, configurable desde Sistema > Correo. Cola en base (MailOutbox) + worker con reintentos. NO usar el relay de tenant.

Puerto por defecto de la API: http://0.0.0.0:46020 (instalador), dev https://localhost:47020.

## Roles de fábrica
Administrador (todo), Gestor de proyectos (proyectos que gestiona y su gente), RRHH (personas, ausencias, feedback, incidencias), Finanzas (costos, tarifas, reportes de rentabilidad), Colaborador (lo propio + muro).

Permisos (QuorumPermissions, `Modulo.Accion`):
Personas.Ver, Personas.Editar, Personas.VerCostos, Personas.EditarCostos;
Clientes.Ver, Clientes.Editar, Contratos.Editar;
Proyectos.Ver, Proyectos.Editar, Proyectos.Asignar;
Tableros.Configurar, Tableros.Sincronizar;
Horas.Cargar, Horas.VerEquipo, Horas.Aprobar, Horas.CerrarPeriodo, Horas.Importar;
Ausencias.Solicitar, Ausencias.Aprobar, Ausencias.Configurar;
Muro.Publicar, Muro.Anunciar, Muro.Moderar;
Rag.Ver, Rag.Editar, Rag.Configurar;
Reportes.Horas, Reportes.Costos, Reportes.Rentabilidad;
Feedback.Propio, Feedback.Evaluar, Feedback.Configurar;
Incidencias.Reportar, Incidencias.Gestionar;
Inventario.Ver, Inventario.Editar;
Sistema.Usuarios, Sistema.Roles, Sistema.Configuracion, Sistema.Auditoria.

Visibilidad: el colaborador ve lo propio. Un gestor ve a quienes le reportan (cadena de ManagerId), a los miembros de equipos que lidera y a los asignados a proyectos que gestiona. Con Horas.VerEquipo/Ausencias.Aprobar actúa sobre esa gente. Administrador ve todo. Centralizar esta regla en un servicio IVisibilityService (Services/Seguridad).

## Modelo de dominio (todas las entidades con Id Guid salvo indicación; auditables)

Seguridad: User (UserName único, Email, PasswordHash, IsActive, MustChangePassword, LastLoginAt, PersonId?), Role (Name, IsSystem), RolePermission (RoleId, Permission), UserRole, UserSession/RefreshToken (revocable), AuditLog (UserId, Action, EntityType, EntityId, Data json, At), PasswordResetToken.

Sistema: CompanyProfile (singleton: Name, LegalName, TaxId, LogoFileId, DefaultCurrency "ARS", ReportingCurrency, WorkdayHours 8, WorkWeek (días hábiles), WeekStartsOn Monday, Timezone "America/Argentina/Buenos_Aires", TimeEntryRules: AllowFutureDays false, MaxHoursPerDay 24, RequireCommentOnOvertime, LockAfterApproval true), SystemSetting (Key, Value, Type), MailSettings (Provider, Host, Port, User, EncryptedPassword, FromAddress, FromName, UseTls), MailOutbox (To, Subject, HtmlBody, Status, Attempts, LastError, SentAt), StoredFile (Name, ContentType, Size, Sha256, Content bytea o ruta), CurrencyRate (Date, FromCurrency, ToCurrency, Rate, Source) actualizada desde DolarApi oficial venta (como Tecton/Bassline) con carga manual posible.

Personas: Person (FirstName, LastName, Email, Phone, DocumentNumber, BirthDate?, HireDate, TerminationDate?, IsExternal, ExternalCompany, Province, Location, JobRoleId, SeniorityId?, ManagerId (Person)?, AvatarFileId?, WorkdayHours? (override), IsActive), JobRole (Name, Hierarchy int, Color), Seniority (Name, Order), Team (Name, Description, LeadPersonId?, IsActive), TeamMember (TeamId, PersonId, From, To?), PersonCostRate (PersonId, ValidFrom DateOnly, MonthlyCost, Currency, MonthlyHours (por defecto WorkdayHours*días hábiles promedio 21), HourlyCost calculado), PersonExternalAccount (PersonId, Provider AzureDevOps|Jira|GitHub|GitLab, ExternalId, DisplayName, Email) usado para mapear asignados de los tableros.

Clientes: Client (Name, TaxId, Industry, IsActive, Notes), ClientContact (ClientId, Name, Email, Phone, Role, ReceivesServiceReport bool), Contract (ClientId, Name, Code, StartDate, EndDate?, BillingMode TimeAndMaterials|FixedPrice|Retainer, Currency, MonthlyHours?, TotalHours?, FixedAmount?, MonthlyFee?, IsActive), ContractRate (ContractId, JobRoleId?, SeniorityId?, HourlyRate) tarifa de venta.

Proyectos: Project (Code único, Name, Description, ClientId?, ContractId?, ManagerPersonId?, StartDate, EndDate?, Status Planned|Active|OnHold|Closed, IsInternal, IsBillable, BudgetHours?, BudgetAmount?, Currency, Color), ProjectAssignment (ProjectId, PersonId, JobRoleId?, From, To?, SoldAllocationPercent, PlannedAllocationPercent, BillRateOverride?), ProjectBoardLink (ProjectId, BoardConnectionId, ExternalProjectId, ExternalProjectName, Filter (área/equipo en Azure, JQL extra en Jira), ImportClosedDays 30).

Tableros: BoardConnection (Name, Provider AzureDevOps|Jira, BaseUrl (https://dev.azure.com/{org} o https://{site}.atlassian.net), UserEmail (Jira), EncryptedToken (DataProtection, nunca se devuelve al cliente), PushHoursBack bool, IsActive, LastSyncAt, LastSyncStatus, LastSyncError), SyncRun (ConnectionId, StartedAt, FinishedAt, Status, ItemsUpserted, Error), WorkItem (ProjectId, Source Internal|AzureDevOps|Jira, ExternalId, ExternalKey, Url, Title, Type, State, StateCategory ToDo|InProgress|Done, AssigneeName, AssigneePersonId?, SprintName, SprintStart?, SprintEnd?, OriginalEstimateHours?, RemainingHours?, CompletedHours?, StoryPoints?, Priority, ParentExternalId, ExternalChangedAt, ClosedAt?, IsActive), ActivityType (Name, RequiresComment, IsBillableDefault, IsActive, Color) p. ej. Desarrollo, Reunión (requiere comentario), Soporte, Capacitación, Gestión.

Horas: Timesheet (PersonId, WeekStart DateOnly lunes, Status Draft|Submitted|Approved|Rejected, SubmittedAt, DecidedById, DecidedAt, RejectionReason), TimeEntry (TimesheetId, PersonId, Date, ProjectId, WorkItemId?, ActivityTypeId?, Hours decimal(5,2) > 0, Comment, IsBillable, ExternalSyncedAt?, ExternalWorklogId?), PeriodClose (Year, Month, ClosedAt, ClosedById, ReopenedAt?), RunningTimer (PersonId único, ProjectId, WorkItemId?, ActivityTypeId?, StartedAt, Comment).
Reglas: no futuro (salvo configuración), máx. por día, comentario obligatorio si la actividad lo pide, solo en proyectos donde la persona está asignada o internos, no se edita una semana Submitted/Approved ni un mes cerrado; día hábil = WorkWeek - feriados - ausencias aprobadas; "horas sin cargar" = días hábiles con menos de WorkdayHours; horas extra = exceso sobre jornada en día hábil + todo lo cargado en no hábil.

Ausencias: AbsenceType (Name, IsPaid, RequiresAttachment, MaxConsecutiveDays?, MaxDaysPerYear?, AnnualAllowanceDays?, AllowanceStartsMonth?, CountsWorkingDaysOnly, AllowHalfDay, HelperMessage, Color, IsActive), AbsenceRequest (PersonId, AbsenceTypeId, StartDate, EndDate, HalfDay, Days decimal, Comment, AttachmentFileId?, Status Pending|Approved|Rejected|Cancelled, DecidedById, DecidedAt, DecisionComment), AbsenceBalance (PersonId, AbsenceTypeId, Year, AllowanceDays, CarriedOverDays, AdjustmentDays, Notes), Holiday (Date, Name, Province? null=nacional).

Comunicación: Channel (Kind General|Announcements|Team|Project, Name, TeamId?, ProjectId?, IsArchived), Post (ChannelId, AuthorUserId, Body (markdown sin HTML crudo), IsPinned, IsAnnouncement, EditedAt?, DeletedAt?, RelatedType?, RelatedId?), PostAttachment (PostId, FileId), Comment (PostId, ParentCommentId?, AuthorUserId, Body, EditedAt?, DeletedAt?), Reaction (TargetType Post|Comment, TargetId, UserId, Emoji) única por (target, user, emoji), Mention (TargetType, TargetId, MentionedUserId), Notification (UserId, Kind, Title, Body, Link, IsRead, CreatedAt), NotificationPreference (UserId, Kind, InApp, Email), ChannelReadState (ChannelId, UserId, LastReadAt).

RAG y reportes: RagFactor (Name, Description, Kind Automatic|Manual, MetricCode (HoursDeviation, ContractConsumption, SprintProgress, Margin, OverdueItems) para automáticos, AmberThreshold, RedThreshold, Weight, IsActive, Order), RagReport (ProjectId, WeekStart, ComputedStatus Green|Amber|Red, OverallStatus, OverrideReason?, Summary, Achievements, Risks, NextSteps, AuthorUserId, PublishedAt?, PostId?), RagReportItem (RagReportId, RagFactorId, Status, Value decimal?, Comment). OverheadCost (Month DateOnly primer día, Category, Description, Amount, Currency, ProjectId? null=general prorrateable).

Feedback: FeedbackCategory (Name, Order), FeedbackCriterion (CategoryId, Name, Description, Order, IsActive), FeedbackCycle (Name, StartDate, EndDate, Status Draft|Open|Closed), FeedbackReview (CycleId, PersonId, ReviewerPersonId, Status Pending|InProgress|Shared|Acknowledged, Strengths, Improvements, Goals, SharedAt, AcknowledgedAt), FeedbackScore (ReviewId, CriterionId, Rating 1..4 Deficiente|Regular|Bueno|Excelente, Comment), FeedbackComment (ReviewId, AuthorUserId, Body).

Incidencias RRHH: HrIncident (SubjectPersonId, ReporterUserId, Title, Description, Category, Severity Low|Medium|High, Status Open|InReview|Resolved, ResolvedAt?, IsConfidential), HrIncidentNote (IncidentId, AuthorUserId, Body, CreatedAt).

Inventario: Asset (Code único, Type Laptop|Monitor|Phone|Peripheral|Other, Brand, Model, SerialNumber, Specs, PurchaseDate?, PurchaseCost?, Currency, Status Available|Assigned|Repair|Lost|Retired, Notes), AssetAssignment (AssetId, PersonId, From, To?, Notes), SoftwareLicense (Name, Vendor, Seats, Cost, Currency, BillingPeriod Monthly|Annual|OneTime, RenewalDate?, Notes), SoftwareLicenseAssignment (LicenseId, PersonId, From, To?).

## Fórmulas
- Costo hora de una persona en fecha D = PersonCostRate vigente en D (último ValidFrom <= D): MonthlyCost / MonthlyHours.
- Costo de una imputación = Hours * costo hora en esa fecha, convertido a la moneda de reporte con CurrencyRate del día (o el último anterior).
- Venta de una imputación (T&M) = Hours * tarifa: BillRateOverride de la asignación > ContractRate por (rol, seniority) > ContractRate por rol > 0. FixedPrice: el ingreso es FixedAmount prorrateado por avance o por mes de vigencia. Retainer: MonthlyFee por mes.
- Margen = venta - (costo de horas + OverheadCost asignado al proyecto + prorrateo de OverheadCost general por horas).
- Ocupación persona/mes = horas imputadas facturables / capacidad (días hábiles * jornada - ausencias).
- RAG automático por factor (umbrales configurables en RagFactor; valores por defecto):
  - HoursDeviation: (horas imputadas / horas presupuestadas a la fecha) - avance de items Done por estimación; ámbar > 10 %, rojo > 25 %.
  - ContractConsumption: horas del mes / horas del contrato del mes contra el % del mes transcurrido; ámbar > 10 % por encima, rojo > 25 %.
  - SprintProgress: % de estimación Done en el sprint actual contra % de tiempo transcurrido; ámbar < -15 %, rojo < -30 %.
  - Margin: margen % acumulado; ámbar < 20 %, rojo < 10 %.
  - OverdueItems: items abiertos con sprint vencido; ámbar >= 1, rojo >= 5.
  Global calculado = peor estado ponderado (cualquier rojo con peso >= 1 => rojo; si no, ámbar si algún ámbar). El gestor puede sobrescribir con motivo obligatorio; queda historial. Publicar un RAG crea un post en el canal del proyecto.

## Conectores de tablero (inspirarse en E:\Desarrollo\TRABAJO CFO\infinityWizard-back, carpeta InfinityWizard.Abstractions/InfinityWizard.Board/Services/BoardStrategy, sin nada de IA)
- Interfaz IBoardProvider (por Provider): TestConnectionAsync, GetProjectsAsync, GetWorkItemsAsync(link, changedSince), PushWorklogAsync(workItem, date, hours, comment) opcional.
- Azure DevOps: Basic ":" + PAT; WIQL por proyecto (y área/equipo) para Task/Bug/User Story/Product Backlog Item cambiados desde X; campos System.Title, System.State, System.WorkItemType, System.AssignedTo, System.IterationPath (+ fechas de la iteración), Microsoft.VSTS.Scheduling.OriginalEstimate, RemainingWork, CompletedWork, StoryPoints, Microsoft.VSTS.Common.Priority, System.Parent, System.ChangedDate, Microsoft.VSTS.Common.ClosedDate. Push: PATCH CompletedWork (+ resta RemainingWork, sin negativos).
- Jira Cloud: Basic email:apiToken; /rest/api/3/search/jql con fields summary,status(statusCategory),issuetype,assignee,timetracking(originalEstimateSeconds,remainingEstimateSeconds,timeSpentSeconds),customfield de sprint (configurable, por defecto customfield_10020),story points (configurable),priority,parent,updated,resolutiondate; paginación por nextPageToken. Push: POST /rest/api/3/issue/{key}/worklog (started, timeSpentSeconds, comment ADF).
- HttpClient por IHttpClientFactory (cliente nombrado por proveedor, sin pisar headers compartidos), Polly/resiliencia estándar, tokens cifrados con IDataProtector (propósito "Quorum.Tableros"), nunca logueados.
- Worker de sincronización cada 15 min (configurable) + botón "Sincronizar ahora". Mapeo de asignado a Person por PersonExternalAccount (email o id).

## UI (ver docs/DISENO-UI.md)
Menú: Inicio (muro + mis pendientes + resumen de mi semana), Mis horas, Ausencias, Proyectos, Equipo (aprobaciones de horas y ausencias, ocupación), Reportes (RAG, horas, costos, rentabilidad, planilla de servicio, horas extra), Personas, Clientes, Feedback, Incidencias, Inventario, Configuración (empresa, usuarios y roles, tableros, tipos de actividad y ausencia, feriados, correo, factores RAG, cotizaciones, auditoría). Ítems sin permiso ocultos.

Mis horas (la pantalla estrella): grilla semanal (filas = tarea/proyecto/actividad, columnas Lun..Dom con total por día y por fila), edición en celda con teclado (Tab/Enter/flechas), panel lateral "Mis tareas" con los work items asignados del sprint (buscador) para agregar fila con un clic, "Copiar semana anterior", "Completar día" (rellena hasta la jornada en la fila elegida), temporizador, indicadores de día incompleto/feriado/ausencia, comentario por celda, botón Enviar semana; estados visibles. Vista mensual calendario como alternativa.
