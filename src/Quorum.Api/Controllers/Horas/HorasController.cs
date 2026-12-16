using Microsoft.AspNetCore.Authorization;

namespace Quorum.Api.Controllers.Horas;

/// <summary>
/// Punto de entrada del módulo Horas (rutas bajo /api/horas). Se pueden agregar más controladores en esta carpeta. Cada acción declara su
/// permiso con [HasPermission(QuorumPermissions...)] y aplica la visibilidad con IVisibilityService.
/// </summary>
[Route("api/horas")]
[Authorize]
public sealed class HorasController : QuorumControllerBase
{
}
