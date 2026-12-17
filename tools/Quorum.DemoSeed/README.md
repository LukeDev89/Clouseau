# Quorum.DemoSeed

Carga datos de prueba en la base de desarrollo: 14 personas (todas con usuario), tres equipos, clientes con contratos, proyectos con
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
| andres.molina | Gerencial |
| sofia.fernandez, mateo.ruiz | Gestor de proyecto; líderes de equipo (publican en el muro de su equipo) |
| lucia.torres | RRHH (publica, fija y exporta los anuncios del muro) |
| valentina.lopez | Finanzas |
| martin.perez, julian.rodriguez, tomas.martinez, camila.sanchez, nicolas.romero, agustina.diaz, federico.alvarez, diego.herrera | Colaborador |

El usuario `admin` no se toca. Las personas que crees a mano entran con el usuario y la contraseña que les des en
Configuración > Usuarios (o al darles acceso desde la persona).

## Equipos, proyectos y tableros

| Equipo | Líder | Integrantes | Proyectos | Conexión de tablero |
| --- | --- | --- | --- | --- |
| Plataforma | Sofía Fernández | Martín, Sofía, Julián, Nicolás, Federico, Diego | AUS-HB, AUS-ONB, LIT-MIG | Azure DevOps Plataforma |
| Producto | Mateo Ruiz | Valentina, Tomás, Camila, Agustina, Lucía, Mateo | AND-ECM, AND-BI | Jira Producto |
| Soporte | Mateo Ruiz | Martín, Agustina, Federico, Mateo | LIT-CRM | Azure DevOps Soporte |

Martín, Agustina y Federico están en dos equipos. `INT-QRM` (interno) no tiene equipo: toda la empresa carga horas ahí. Además del
equipo, cada persona ve los proyectos que gestiona o en los que está (o estuvo) asignada.

## Qué ve cada usuario

Sin un permiso de alcance total, cada usuario ve solo lo de sus equipos: los equipos en los que está o que lidera, sus integrantes, los
proyectos de esos equipos (más los que gestiona o tiene asignados) y los clientes de esos proyectos. Un id ajeno por URL o por la API da 404.

| Usuario | Ve |
| --- | --- |
| laura.gomez (Administrador) | Todo. |
| andres.molina (Gerencial) | Todos los equipos, personas, proyectos, clientes, horas, ausencias y reportes; completa el RAG de cualquier proyecto. No está en ningún equipo ni aprueba horas. |
| sofia.fernandez (Gestor, líder de Plataforma) | Plataforma: su gente, sus proyectos y sus clientes; aprueba horas y ausencias de su gente y configura la conexión "Azure DevOps Plataforma". No ve Producto ni Soporte. |
| mateo.ruiz (Gestor, líder de Producto y Soporte) | Producto y Soporte con sus proyectos; configura "Jira Producto" y "Azure DevOps Soporte". |
| lucia.torres (RRHH) | Todas las personas y equipos, todas las ausencias, feedback, incidencias e inventario. Proyectos y clientes, solo los de Producto (su equipo) y los asignados; sin costos. |
| valentina.lopez (Finanzas) | Todas las personas, proyectos, clientes, costos, tarifas y reportes de rentabilidad. |
| martin.perez (Colaborador en Plataforma y Soporte) | Sus horas y ausencias; las personas y los proyectos de Plataforma y Soporte (y los que tiene asignados). No ve Producto. |
| julian.rodriguez y el resto de colaboradores | Lo propio y lo de su equipo. |

Para probar la interfaz de un líder técnico: `sofia.fernandez`; de un desarrollador: `martin.perez`; de gerencia: `andres.molina`.

## Seguridad

- Nunca borra nada. Si la base ya tiene la demo (usuario `laura.gomez` o la marca `DemoSeed.SeededAt` en SystemSettings), avisa y sale.
- Si hay datos cargados a mano, agrega la demo sin tocarlos: los nombres únicos que ya existen llevan sufijo (`martin.perez2`, `AUS-HB-2`).
- No hay `--reset-demo`: lo sembrado no se puede separar con certeza de lo que se cargue después sobre esas personas y proyectos.
- En una base vacía crea el `admin` como la API y deja su contraseña inicial donde la deja la API (`C:\ProgramData\Bassline\ServerData\Quorum-v1.0\initial-admin.txt`, la carpeta de datos del servidor del SDK, o la de `BASSLINE_SERVER_DATA_DIR`); con `--connection`, en esa misma carpeta como `initial-admin-<base>.txt`. Nunca dentro del repositorio.

## Licencia

Los usuarios no consumen puestos: en Quorum un puesto es un navegador vinculado a la licencia del servidor. En Development la API usa el
salto de desarrollo del SDK, así que todos los usuarios de demo entran desde el mismo navegador sin activar nada.
