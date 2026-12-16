using Quorum.Contracts.Comun;
using Refit;

namespace Quorum.Contracts.Comunicacion;

/// <summary>
/// API del módulo Comunicacion (rutas bajo /api/comunicacion). La web ya la registra (por reflexión de [QuorumApi]): el módulo solo agrega
/// métodos acá y sus DTOs en esta carpeta.
/// </summary>
[QuorumApi]
public interface IComunicacionApi
{
}
