using Refit;

namespace Quorum.Contracts.Common;

/// <summary>
/// Light searches for the web's shared pickers (QPersonPicker, QProjectPicker). They respect visibility: whoever lacks
/// People.View only finds their own people; whoever lacks Projects.View, the projects they are assigned to or manage.
/// </summary>
[QuorumApi]
public interface ILookupsApi
{
	[Get("/api/lookups/people")]
	Task<IReadOnlyList<LookupItem>> PeopleAsync([Query] string? search = null, [Query] bool includeInactive = false, [Query] int take = 20, CancellationToken cancellationToken = default);

	[Get("/api/lookups/projects")]
	Task<IReadOnlyList<LookupItem>> ProjectsAsync([Query] string? search = null, [Query] bool includeClosed = false, [Query] int take = 20, CancellationToken cancellationToken = default);
}
