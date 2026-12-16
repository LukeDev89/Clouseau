using Quorum.Model.Communication;

namespace Quorum.Services.Communication;

/// <summary>
/// Implementation of the cross-module hook <see cref="IWallPublisher"/>: other modules (for example Reports when a RAG is published)
/// post on the wall. The team or project channel is created if it does not exist yet.
/// </summary>
public sealed class WallPublisher(IWallService wall) : IWallPublisher
{
	public Task<Guid> PublishAsync(SystemPost post, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(post);
		if (!Enum.TryParse<ChannelKind>(post.Kind, ignoreCase: true, out var kind) || !Enum.IsDefined(kind))
			throw new ValidationRuleException($"Tipo de canal desconocido: {post.Kind}.");
		return wall.CreateSystemPostAsync(kind, post.TeamId, post.ProjectId, post.AuthorUserId, post.Body,
			post.RelatedType, post.RelatedId, cancellationToken);
	}
}
