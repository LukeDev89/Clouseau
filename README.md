# Quorum

Gestión de horas, proyectos y equipo de Bassline (reemplaza a Clouseau). Una instalación es una empresa. La API (ASP.NET Core) sirve
también la web (Blazor WebAssembly + MudBlazor). Base PostgreSQL. Licencia Bassline como servidor delegado (AppId `Quorum-v1.0`).

La especificación funcional está en `docs/ESPECIFICACION.md` y el diseño visual en `docs/DISENO-UI.md`. Las convenciones para trabajar
en el código, en `CLAUDE.md`.

## Estructura

| Proyecto | Qué tiene |
| --- | --- |
| `src/Quorum.Model` | Entidades por módulo (`<Modulo>/`). Guid v7, `AuditableEntity`, DateOnly para fechas, DateTimeOffset UTC para instantes. |
| `src/Quorum.Persistence` | `QuorumDbContext` (PostgreSQL), una configuración EF por entidad en `Configurations/<Modulo>/`, migración `InitialCreate`. |
| `src/Quorum.Services` | Reglas de negocio por módulo. Common (calendario laboral, costo hora, moneda, paginado), Security, Settings, Notifications. |
| `src/Quorum.Contracts` | DTOs, interfaces Refit `I<Modulo>Api`, permisos (`QuorumPermissions`) y códigos de error. |
| `src/Quorum.Api` | Controladores, JWT, licencia, workers (correo, cotizaciones), hosting de la web. |
| `src/Quorum.Web` | Shell, componentes `Q*`, páginas por módulo y recursos es/en. |
| `tests/Quorum.Testing` | `QuorumApiFactory`, `PostgresServer` (Testcontainers), `TestData`, dobles. |
| `tests/Quorum.UnitTests` | Reglas puras. |
| `tests/Quorum.IntegrationTests` | API real contra Postgres. |
| `tests/Quorum.UiE2E` | Playwright (Chromium) sobre la web publicada. |

## Requisitos

- SDK de .NET 11 y `dotnet-ef` 11.
- Feed local de Bassline (`../Bassline/ops/nuget`, ver `NuGet.config`).
- Docker Desktop corriendo para las pruebas de integración y de interfaz (o `QUORUM_TEST_POSTGRES` con una cadena a un Postgres propio).
- Chromium de Playwright para UiE2E: `pwsh tests/Quorum.UiE2E/bin/Debug/net11.0/playwright.ps1 install chromium`.

## Desarrollo

La base de desarrollo es la base `Quorum` del Postgres de develop. La cadena sin contraseña está en `src/Quorum.Api/appsettings.Development.json`;
la completa user-secrets (id `quorum-api-dev`):

```
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=...;Database=Quorum;Username=postgres;Password=..." --project src/Quorum.Api
```

```
dotnet build Quorum.slnx
dotnet run --project src/Quorum.Api          # https://localhost:47020 (API + web)
```

Al arrancar, la API aplica las migraciones y siembra los datos de fábrica (roles, tipos de actividad y de ausencia, feriados, factores RAG,
canales y el usuario `admin`). Si `Seed:AdminPassword` no está configurada, la contraseña inicial del admin queda en
`<carpeta de datos>/initial-admin.txt` y se pide cambiarla en el primer ingreso. La licencia es la del SDK de Bassline (servidor delegado:
`AddBasslineServerLicense` + `MapBasslineDelegatedLicenseEndpoints`; la web es cliente delegado). En Development usa el salto de desarrollo
del SDK (`BasslineServerLicense:AllowDevelopmentBypass`, solo con la API compilada en Debug).

Regla de la licencia del servidor: si no es válida (sin activar, vencida, suspendida o dada de baja) nadie inicia sesión, ni el
administrador. La API responde 503 en `/api` (login, refresco, cambio de clave, recuperación y todo lo que use una sesión abierta) y en
`/hubs`; solo quedan abiertos la web, `/health`, los endpoints de licencia del SDK y la descarga del informe de servicio. La web muestra la
pantalla de licencia del SDK (`BasslineAppShell`), nunca el login: sin activar, vencida o dada de baja ofrece «Activar con una licencia»
(la clave activa o renueva la licencia del servidor, sin sesión, desde el propio equipo servidor) y «Reintentar»; suspendida, solo
«Reintentar» (el aviso dice que nadie entra hasta que Bassline la rehabilite). Si la licencia cae con la web abierta (en la app o en el login), el vigía del SDK (`BasslineAuth:ServerLicenseWatchSeconds`,
60 s por defecto, en `wwwroot/appsettings.json`) o el primer pedido rechazado por la API llevan a esa pantalla.

Migraciones (una sola mientras no haya producción; si cambia el modelo se regenera):

```
cd src
dotnet ef migrations add InitialCreate -p Quorum.Persistence -s Quorum.Persistence -o Migrations
dotnet ef database update -p Quorum.Persistence -s Quorum.Persistence
```

## Pruebas

```
dotnet test Quorum.slnx
dotnet test tests/Quorum.UnitTests
dotnet test tests/Quorum.IntegrationTests
dotnet test tests/Quorum.UiE2E            # publica Quorum.Web en Release (QUORUM_E2E_CONFIGURATION=Debug para Debug)
```

UiE2E incluye `DevelopmentRunTests`, que corre la API como Visual Studio (`dotnet run` en Debug y Development, salto de licencia
del SDK, web del build de Debug) contra una base propia de Testcontainers, nunca contra la base de desarrollo.

La licencia real del servidor se prueba sin el salto de desarrollo, contra un Bassline falso (`tests/Quorum.Testing/FakeBassline.cs`,
`ServerLicenseEnvironment` y `ServerLicenseControl`: activar, llevar la licencia a sin activar, vencida, suspendida o dada de baja y
restaurarla): `Security/ServerLicenseTests` (integración, 503 en todos los caminos de sesión en los cuatro estados) y
`Shell/ServerLicenseUiTests` (UiE2E con `LicenseUiFixture`: el navegador toma su asiento con la clave, la pantalla de licencia del SDK en
los cuatro estados, la activación sin sesión y la caída con la sesión del admin abierta, navegando y después de cerrar sesión).
