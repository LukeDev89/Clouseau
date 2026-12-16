using Microsoft.AspNetCore.Authorization;

namespace Quorum.Api.Controllers.Inventario;

/// <summary>
/// Punto de entrada del módulo Inventario (rutas bajo /api/inventario). Se pueden agregar más controladores en esta carpeta. Cada acción declara su
/// permiso con [HasPermission(QuorumPermissions...)] y aplica la visibilidad con IVisibilityService.
/// </summary>
[Route("api/inventario")]
[Authorize]
public sealed class InventarioController : QuorumControllerBase
{
}
