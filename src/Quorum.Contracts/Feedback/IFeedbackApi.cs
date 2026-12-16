using Quorum.Contracts.Comun;
using Refit;

namespace Quorum.Contracts.Feedback;

/// <summary>
/// API del módulo Feedback (rutas bajo /api/feedback). La web ya la registra (por reflexión de [QuorumApi]): el módulo solo agrega
/// métodos acá y sus DTOs en esta carpeta.
/// </summary>
[QuorumApi]
public interface IFeedbackApi
{
}
