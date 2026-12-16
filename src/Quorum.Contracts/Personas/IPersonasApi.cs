using Quorum.Contracts.Comun;
using Refit;

namespace Quorum.Contracts.Personas;

/// <summary>
/// API del módulo Personas (rutas bajo /api/personas). La web ya la registra (por reflexión de [QuorumApi]): el módulo solo agrega
/// métodos acá y sus DTOs en esta carpeta.
/// </summary>
[QuorumApi]
public interface IPersonasApi
{
}
