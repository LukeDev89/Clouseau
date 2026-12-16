using Microsoft.AspNetCore.Authorization;

namespace Quorum.Api.Controllers.Feedback;

/// <summary>
/// Punto de entrada del módulo Feedback (rutas bajo /api/feedback). Se pueden agregar más controladores en esta carpeta. Cada acción declara su
/// permiso con [HasPermission(QuorumPermissions...)] y aplica la visibilidad con IVisibilityService.
/// </summary>
[Route("api/feedback")]
[Authorize]
public sealed class FeedbackController : QuorumControllerBase
{
}
