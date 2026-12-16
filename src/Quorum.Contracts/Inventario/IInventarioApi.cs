using Quorum.Contracts.Comun;
using Refit;

namespace Quorum.Contracts.Inventario;

/// <summary>
/// API del módulo Inventario (rutas bajo /api/inventario). La web ya la registra (por reflexión de [QuorumApi]): el módulo solo agrega
/// métodos acá y sus DTOs en esta carpeta.
/// </summary>
[QuorumApi]
public interface IInventarioApi
{
}
