using Microsoft.AspNetCore.Authorization;

namespace Quorum.Api.Controllers.Reportes;

/// <summary>
/// Punto de entrada del módulo Reportes (rutas bajo /api/reportes). Se pueden agregar más controladores en esta carpeta. Cada acción declara su
/// permiso con [HasPermission(QuorumPermissions...)] y aplica la visibilidad con IVisibilityService.
/// </summary>
[Route("api/reportes")]
[Authorize]
public sealed class ReportesController : QuorumControllerBase
{
}
