using Quorum.Model.Comunicacion;

namespace Quorum.Services.Comunicacion;

/// <summary>
/// Implementation of the cross-module hook <see cref="IPublicadorEnMuro"/>: other modules (for example Reportes when a RAG is published)
/// post on the wall. The team or project channel is created if it does not exist yet.
/// </summary>
public sealed class WallPublisher(IWallService wall) : IPublicadorEnMuro
{
	public Task<Guid> PublicarAsync(PublicacionDeSistema publicacion, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(publicacion);
		if (!Enum.TryParse<ChannelKind>(publicacion.Kind, ignoreCase: true, out var kind) || !Enum.IsDefined(kind))
			throw new ValidationRuleException($"Tipo de canal desconocido: {publicacion.Kind}.");
		return wall.CreateSystemPostAsync(kind, publicacion.TeamId, publicacion.ProjectId, publicacion.AuthorUserId, publicacion.Body,
			publicacion.RelatedType, publicacion.RelatedId, cancellationToken);
	}
}
