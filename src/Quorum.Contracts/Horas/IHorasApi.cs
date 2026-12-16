using Quorum.Contracts.Comun;
using Refit;

namespace Quorum.Contracts.Horas;

/// <summary>
/// API del módulo Horas (rutas bajo /api/horas). La web ya la registra (por reflexión de [QuorumApi]): el módulo solo agrega
/// métodos acá y sus DTOs en esta carpeta.
/// </summary>
[QuorumApi]
public interface IHorasApi
{
}
