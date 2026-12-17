# Quorum.DemoSeed

Carga datos de prueba en la base de desarrollo: 13 personas (todas con usuario), equipos, clientes con contratos, proyectos con
asignaciones y tareas, unas 14 semanas de horas hasta hoy (días hábiles, sin feriados ni ausencias aprobadas; septiembre a noviembre
aprobados y cerrados, la semana pasada enviada o rechazada, la actual en borrador), ausencias, muro (anuncios de RRHH, uno fijado con imagen y formulario respondido, y los muros de los equipos Plataforma y Producto), RAG, feedback, incidencias,
inventario, costos indirectos y notificaciones. Los datos están en `DemoData.cs`, que también usan las capturas de `Quorum.UiE2E`.

```
dotnet run --project tools/Quorum.DemoSeed                 # la base de Quorum.Api en Development
dotnet run --project tools/Quorum.DemoSeed -- --dry-run    # solo muestra qué hay
dotnet run --project tools/Quorum.DemoSeed -- --connection "Host=...;Database=...;Username=...;Password=..."
```

Lee la misma configuración que la API en Development (`src/Quorum.Api/appsettings*.json`, user-secrets `quorum-api-dev`, variables de
entorno), aplica las migraciones pendientes y los datos de fábrica, y recién ahí siembra.

## Usuarios

Contraseña de todos: **`Quorum.2026`** (no se pide cambiarla).

| Usuario | Rol |
| --- | --- |
| laura.gomez | Administrador |
| sofia.fernandez, mateo.ruiz | Gestor de proyecto; líderes de Plataforma y Producto (publican en el muro de su equipo) |
| lucia.torres | RRHH (publica, fija y exporta los anuncios del muro) |
| valentina.lopez | Finanzas |
| martin.perez, julian.rodriguez, tomas.martinez, camila.sanchez, nicolas.romero, agustina.diaz, federico.alvarez, diego.herrera | Colaborador |

El usuario `admin` no se toca. Las personas que crees a mano entran con el usuario y la contraseña que les des en
Configuración > Usuarios (o al darles acceso desde la persona).

## Seguridad

- Nunca borra nada. Si la base ya tiene la demo (usuario `laura.gomez` o la marca `DemoSeed.SeededAt` en SystemSettings), avisa y sale.
- Si hay datos cargados a mano, agrega la demo sin tocarlos: los nombres únicos que ya existen llevan sufijo (`martin.perez2`, `AUS-HB-2`).
- No hay `--reset-demo`: lo sembrado no se puede separar con certeza de lo que se cargue después sobre esas personas y proyectos.
- En una base vacía crea el `admin` como la API y deja su contraseña inicial en `initial-admin-<base>.txt` en la carpeta actual.

## Licencia

Los usuarios no consumen puestos: en Quorum un puesto es un navegador vinculado a la licencia del servidor. En Development la API usa el
salto de desarrollo del SDK, así que todos los usuarios de demo entran desde el mismo navegador sin activar nada.
