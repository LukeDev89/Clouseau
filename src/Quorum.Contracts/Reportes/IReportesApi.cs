using Quorum.Contracts.Comun;
using Refit;

namespace Quorum.Contracts.Reportes;

/// <summary>
/// API del módulo Reportes (rutas bajo /api/reportes). La web ya la registra (por reflexión de [QuorumApi]): el módulo solo agrega
/// métodos acá y sus DTOs en esta carpeta.
/// </summary>
[QuorumApi]
public interface IReportesApi
{
}
