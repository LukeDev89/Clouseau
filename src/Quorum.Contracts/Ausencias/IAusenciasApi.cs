using Quorum.Contracts.Comun;
using Refit;

namespace Quorum.Contracts.Ausencias;

/// <summary>
/// API del módulo Ausencias (rutas bajo /api/ausencias). La web ya la registra (por reflexión de [QuorumApi]): el módulo solo agrega
/// métodos acá y sus DTOs en esta carpeta.
/// </summary>
[QuorumApi]
public interface IAusenciasApi
{
}
