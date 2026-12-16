namespace Quorum.Services.Comun;

/// <summary>
/// Envía al tablero externo (Azure DevOps / Jira) las horas cargadas sobre un work item sincronizado.
/// Lo implementa el módulo Tableros (puede haber cero o más implementaciones registradas); el módulo Horas
/// lo invoca resolviendo <c>IEnumerable&lt;IPublicadorDeHorasExternas&gt;</c>, así ninguno depende del otro.
/// </summary>
public interface IPublicadorDeHorasExternas
{
	/// <summary>Publica (o actualiza) en el tablero las horas de la imputación. No debe lanzar por errores del proveedor: los registra.</summary>
	Task PublicarAsync(Guid timeEntryId, CancellationToken cancellationToken = default);

	/// <summary>Quita del tablero lo publicado para una imputación borrada, si el proveedor lo permite.</summary>
	Task RetirarAsync(Guid timeEntryId, CancellationToken cancellationToken = default);
}

/// <summary>Publicación en el muro hecha por otro módulo (por ejemplo, Reportes al publicar un RAG).</summary>
/// <param name="Kind">Tipo de canal: General, Announcements, Team o Project.</param>
/// <param name="TeamId">Equipo, si el canal es de equipo.</param>
/// <param name="ProjectId">Proyecto, si el canal es de proyecto.</param>
/// <param name="AuthorUserId">Usuario autor.</param>
/// <param name="Body">Texto en markdown (sin HTML crudo).</param>
/// <param name="RelatedType">Entidad relacionada (por ejemplo "RagReport").</param>
/// <param name="RelatedId">Id de la entidad relacionada.</param>
public sealed record PublicacionDeSistema(
	string Kind,
	Guid? TeamId,
	Guid? ProjectId,
	Guid AuthorUserId,
	string Body,
	string? RelatedType = null,
	Guid? RelatedId = null);

/// <summary>
/// Publica en el muro desde otro módulo. Lo implementa Comunicación (crea el canal del equipo o proyecto si no existe).
/// Quien lo usa resuelve <c>IEnumerable&lt;IPublicadorEnMuro&gt;</c> y toma el primero si hay; sin implementación no publica.
/// </summary>
public interface IPublicadorEnMuro
{
	/// <summary>Crea el post y devuelve su Id.</summary>
	Task<Guid> PublicarAsync(PublicacionDeSistema publicacion, CancellationToken cancellationToken = default);
}
