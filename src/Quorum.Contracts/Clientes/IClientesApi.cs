using Quorum.Contracts.Comun;
using Refit;

namespace Quorum.Contracts.Clientes;

/// <summary>
/// API del módulo Clientes (rutas bajo /api/clientes). La web ya la registra (por reflexión de [QuorumApi]): el módulo solo agrega
/// métodos acá y sus DTOs en esta carpeta.
/// </summary>
[QuorumApi]
public interface IClientesApi
{
}
