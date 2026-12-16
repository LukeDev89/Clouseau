using Microsoft.AspNetCore.Authorization;

namespace Quorum.Api.Controllers.Clientes;

/// <summary>
/// Punto de entrada del módulo Clientes (rutas bajo /api/clientes). Se pueden agregar más controladores en esta carpeta. Cada acción declara su
/// permiso con [HasPermission(QuorumPermissions...)] y aplica la visibilidad con IVisibilityService.
/// </summary>
[Route("api/clientes")]
[Authorize]
public sealed class ClientesController : QuorumControllerBase
{
}
