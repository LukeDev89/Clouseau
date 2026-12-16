using Quorum.Contracts.Comun;
using Refit;

namespace Quorum.Contracts.Tableros;

/// <summary>
/// API del módulo Tableros (rutas bajo /api/tableros). La web ya la registra (por reflexión de [QuorumApi]): el módulo solo agrega
/// métodos acá y sus DTOs en esta carpeta.
/// </summary>
[QuorumApi]
public interface ITablerosApi
{
}
