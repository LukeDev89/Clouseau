using Refit;

namespace Quorum.Contracts.Comun;

/// <summary>
/// Búsquedas livianas para los selectores compartidos de la web (QSelectorPersona, QSelectorProyecto). Respetan la visibilidad: quien no
/// tiene Personas.Ver solo encuentra a su gente; quien no tiene Proyectos.Ver, los proyectos donde está asignado o que gestiona.
/// </summary>
[QuorumApi]
public interface ILookupsApi
{
	[Get("/api/lookups/personas")]
	Task<IReadOnlyList<LookupItem>> PersonasAsync([Query] string? search = null, [Query] bool includeInactive = false, [Query] int take = 20, CancellationToken cancellationToken = default);

	[Get("/api/lookups/proyectos")]
	Task<IReadOnlyList<LookupItem>> ProyectosAsync([Query] string? search = null, [Query] bool includeClosed = false, [Query] int take = 20, CancellationToken cancellationToken = default);
}
