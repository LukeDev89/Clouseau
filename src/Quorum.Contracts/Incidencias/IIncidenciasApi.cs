using Quorum.Contracts.Comun;
using Refit;

namespace Quorum.Contracts.Incidencias;

/// <summary>
/// API del módulo Incidencias (rutas bajo /api/incidencias). La web ya la registra (por reflexión de [QuorumApi]): el módulo solo agrega
/// métodos acá y sus DTOs en esta carpeta.
/// </summary>
[QuorumApi]
public interface IIncidenciasApi
{
}
