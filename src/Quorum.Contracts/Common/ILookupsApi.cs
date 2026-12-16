using Refit;

namespace Quorum.Contracts.Common;

/// <summary>
/// Búsquedas livianas para los selectores compartidos de la web (QPersonPicker, QProjectPicker). Respetan la visibility: quien no
/// has People.View only encuentra a su people; quien no has Projects.View, los projects donde está assigned o que gestiona.
/// </summary>
[QuorumApi]
public interface ILookupsApi
{
	[Get("/api/lookups/people")]
	Task<IReadOnlyList<LookupItem>> PeopleAsync([Query] string? search = null, [Query] bool includeInactive = false, [Query] int take = 20, CancellationToken cancellationToken = default);

	[Get("/api/lookups/projects")]
	Task<IReadOnlyList<LookupItem>> ProjectsAsync([Query] string? search = null, [Query] bool includeClosed = false, [Query] int take = 20, CancellationToken cancellationToken = default);
}
