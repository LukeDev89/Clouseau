namespace Quorum.Services.Common;

/// <summary>
/// Envía al tablero externo (Azure DevOps / Jira) las hours cargadas sobre un work item sincronizado.
/// Lo implementa el módulo Boards (can haber cero o más implementaciones registradas); el módulo TimeTracking
/// lo invoca resolviendo <c>IEnumerable&lt;IExternalHoursPublisher&gt;</c>, así ninguno depende del other.
/// </summary>
public interface IExternalHoursPublisher
{
	/// <summary>Publica (o updates) en el tablero las hours de la imputación. No must lanzar por errors del provider: los registra.</summary>
	Task PublishAsync(Guid timeEntryId, CancellationToken cancellationToken = default);

	/// <summary>Quita del tablero lo published para una imputación borrada, si el provider lo allows.</summary>
	Task WithdrawAsync(Guid timeEntryId, CancellationToken cancellationToken = default);
}

/// <summary>Publicación en el wall hecha por other módulo (por ejemplo, Reports al publish un RAG).</summary>
/// <param name="Kind">Type de channel: General, Announcements, Team o Project.</param>
/// <param name="TeamId">Team, si el channel es de team.</param>
/// <param name="ProjectId">Project, si el channel es de project.</param>
/// <param name="AuthorUserId">User autor.</param>
/// <param name="Body">Text en markdown (sin HTML crudo).</param>
/// <param name="RelatedType">Entidad relacionada (por ejemplo "RagReport").</param>
/// <param name="RelatedId">Id de la entidad relacionada.</param>
public sealed record SystemPost(
	string Kind,
	Guid? TeamId,
	Guid? ProjectId,
	Guid AuthorUserId,
	string Body,
	string? RelatedType = null,
	Guid? RelatedId = null);

/// <summary>
/// Publica en el wall from other módulo. Lo implementa Comunicación (crea el channel del team o project si no existe).
/// Siempre está registrado (Comunicación); las pruebas pueden reemplazarlo.
/// </summary>
public interface IWallPublisher
{
	/// <summary>Crea el post y devuelve su Id.</summary>
	Task<Guid> PublishAsync(SystemPost post, CancellationToken cancellationToken = default);
}
