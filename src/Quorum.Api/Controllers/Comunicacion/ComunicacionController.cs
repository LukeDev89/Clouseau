using Microsoft.AspNetCore.Authorization;

namespace Quorum.Api.Controllers.Comunicacion;

/// <summary>
/// Punto de entrada del módulo Comunicacion (rutas bajo /api/comunicacion). Se pueden agregar más controladores en esta carpeta. Cada acción declara su
/// permiso con [HasPermission(QuorumPermissions...)] y aplica la visibilidad con IVisibilityService.
/// </summary>
[Route("api/comunicacion")]
[Authorize]
public sealed class ComunicacionController : QuorumControllerBase
{
}
