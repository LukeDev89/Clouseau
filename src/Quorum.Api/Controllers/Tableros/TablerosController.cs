using Microsoft.AspNetCore.Authorization;

namespace Quorum.Api.Controllers.Tableros;

/// <summary>
/// Punto de entrada del módulo Tableros (rutas bajo /api/tableros). Se pueden agregar más controladores en esta carpeta. Cada acción declara su
/// permiso con [HasPermission(QuorumPermissions...)] y aplica la visibilidad con IVisibilityService.
/// </summary>
[Route("api/tableros")]
[Authorize]
public sealed class TablerosController : QuorumControllerBase
{
}
