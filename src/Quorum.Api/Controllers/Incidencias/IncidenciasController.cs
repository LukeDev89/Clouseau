using Microsoft.AspNetCore.Authorization;

namespace Quorum.Api.Controllers.Incidencias;

/// <summary>
/// Punto de entrada del módulo Incidencias (rutas bajo /api/incidencias). Se pueden agregar más controladores en esta carpeta. Cada acción declara su
/// permiso con [HasPermission(QuorumPermissions...)] y aplica la visibilidad con IVisibilityService.
/// </summary>
[Route("api/incidencias")]
[Authorize]
public sealed class IncidenciasController : QuorumControllerBase
{
}
