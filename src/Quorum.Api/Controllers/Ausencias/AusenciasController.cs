using Microsoft.AspNetCore.Authorization;

namespace Quorum.Api.Controllers.Ausencias;

/// <summary>
/// Punto de entrada del módulo Ausencias (rutas bajo /api/ausencias). Se pueden agregar más controladores en esta carpeta. Cada acción declara su
/// permiso con [HasPermission(QuorumPermissions...)] y aplica la visibilidad con IVisibilityService.
/// </summary>
[Route("api/ausencias")]
[Authorize]
public sealed class AusenciasController : QuorumControllerBase
{
}
