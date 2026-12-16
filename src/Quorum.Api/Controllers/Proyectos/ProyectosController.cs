using Microsoft.AspNetCore.Authorization;

namespace Quorum.Api.Controllers.Proyectos;

/// <summary>
/// Punto de entrada del módulo Proyectos (rutas bajo /api/proyectos). Se pueden agregar más controladores en esta carpeta. Cada acción declara su
/// permiso con [HasPermission(QuorumPermissions...)] y aplica la visibilidad con IVisibilityService.
/// </summary>
[Route("api/proyectos")]
[Authorize]
public sealed class ProyectosController : QuorumControllerBase
{
}
