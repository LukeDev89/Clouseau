# Integración de Quorum con Bassline

Quorum es un producto enlatado: el cliente compra un plan con puestos, instala la API en su servidor y la gente lo usa con el navegador desde
la red de la empresa. No es SaaS ni multi-tenant. La API es el servidor delegado de la licencia y sirve la web (Blazor WebAssembly); cada
navegador vinculado ocupa un puesto del plan. Si la licencia del servidor no vale, nadie entra: la API responde 503 y la web muestra la
pantalla de licencia del SDK pidiendo la renovación.

## Regla

Integrar Bassline en Quorum es: paquetes del SDK + la identidad en código (`QuorumBassline`) + las líneas de registro de `Program.cs`. Quorum
no tiene código de licencias propio (ni clases ni páginas), y el AppId está en un solo lugar. Lo verifica
`tests/Quorum.UnitTests/Architecture/BasslineIntegrationRuleTests.cs`.

## 1. Qué hay en el repositorio

| Pieza | Dónde | Qué hace |
| --- | --- | --- |
| Paquetes | `Directory.Packages.props` | `Bassline.AuthSDK`, `Bassline.AspNetCore`, `Bassline.Components`, `Bassline.Database`, `Bassline.Security`, `Bassline.Mail` |
| Formulario del portal | `bassline.json` (raíz) | Solo precarga el formulario de la app en el portal de creadores. La app no lo lee |
| Identidad y reglas | `src/Quorum.Contracts/QuorumBassline.cs` | `appId` (lo asignó Bassline al crear la app), nombre, subtítulo, `storageKey`, ruta del estado de la licencia; sin licencias anexas; administrador del servidor = claim `permission` `System.Settings`; ruta pública que sigue abierta sin licencia: `/api/reports/service-report/download` |
| Registro de la API | `src/Quorum.Api/Program.cs` | `AddBasslineServerLicense(builder.Configuration, o => ...)` con `QuorumBassline`, `UseBasslineServerLicense()`, `MapBasslineDelegatedLicenseEndpoints()`; carpeta de datos con `BasslineServerLicenseOptions.DefaultDataFolder(QuorumBassline.AppId)` |
| Registro de la web | `src/Quorum.Web/Program.cs` | `AddBasslineBlazorWasm(builder.Configuration, ...)` con `QuorumBassline` (`DelegatedClient`), `AddBasslineDeviceSigning()` en los clientes HTTP y `AddBasslineSupportHttpClient()` con la sesión del usuario |

## 2. Lo que resuelve el SDK

| Punto | Cómo |
| --- | --- |
| Licencia del servidor | Ciclo con Bassline, aprovisionamiento del instalador (clave en `license-key.json` o `server.blic`), middleware que exige la licencia en `/api` y `/hubs` |
| Puestos | Cada navegador firma con WebCrypto (`AddBasslineDeviceSigning`) y toma su puesto con la clave; el login lo exige |
| Pantallas | Estado de la licencia (`/license/status`), activación (`/license`) y contacto con el soporte de Bassline (`/license/support`), en español e inglés |
| Contacto con Bassline | La página del SDK envía a `POST /api/License/support/contact` de la API; solo un administrador; el servidor lo reenvía con su licencia y el navegador nunca habla con Bassline |
| Licencia perdida en uso | La detección del SDK revalida y lleva al estado de la licencia |
| Aviso de actualización | Compara con la versión del ensamblado de la web |

En la web, el menú del usuario tiene «Licencia» (`/license/status`) y Configuración > Soporte y licencia enlaza al estado de la licencia y al
contacto con Bassline (pantallas del SDK).

## 3. Instalación en el servidor del cliente

- El paquete servidor (`installerProfile` de `bassline.json`) instala `Quorum.Api.exe` como Servicio de Windows, PostgreSQL y pide la clave
  de licencia; la API se activa sola con ella al arrancar.
- HTTPS (`installerProfile.serverHttps`, puerto 46443): el instalador genera el certificado del equipo y configura Kestrel. La gente entra a
  `https://SERVIDOR:46443` y confía en `server.crt` (o se usa el certificado de la empresa con `--https-pfx`).
- No hay cliente para instalar: `frontendDelivery` `0` y plataformas Windows + Web (`33`).

## 4. Actualizaciones

El Loader del paquete servidor detiene el servicio, actualiza y lo reinicia, y vuelve a aplicar `installerSettings` (incluido el endpoint
HTTPS). Los navegadores recargan la web nueva.

## 5. Datos, carpetas, logs y TLS

| Qué | Dónde |
| --- | --- |
| Datos del servidor (JWT, admin inicial, DataProtection, `.lic`) | `%ProgramData%\Bassline\ServerData\<appId>` (`BASSLINE_SERVER_DATA_DIR` la cambia) |
| Clave y `.blic` del instalador | `%ProgramData%\Bassline\ServerLicense\<appId>` |
| Certificado HTTPS | `%ProgramData%\Bassline\ServerTls\<appId>` (`server.crt`, `server.key`) |
| Logs | Carpeta de logs del SDK (`BASSLINE_LOGS_DIR`) |

## 6. Verificación

- `tests/Quorum.UnitTests/Architecture/BasslineIntegrationRuleTests.cs`: nada de licencias en `src` y el `appId` solo en `QuorumBassline`.
- `tests/Quorum.IntegrationTests/Security/ServerLicenseProvisioningTests.cs`: clave aprovisionada, clave rechazada, `.blic` de servidor sin
  red, `.blic` de escritorio rechazado, activación solo para administradores y contacto con Bassline por el relevo del SDK.
- `tests/Quorum.UiE2E/Shell/ServerLicenseUiTests.cs`: la licencia en el navegador real, incluido el contacto con Bassline.
- `Bassline.Ecosystem.E2E` (`run-ecosystem-e2e.ps1 -Delegated -Filter Quorum`): licencia delegada contra Bassline real, navegador real y la
  instalación aprovisionada.
