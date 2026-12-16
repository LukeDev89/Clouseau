using Quorum.Contracts.Comun;
using Refit;

namespace Quorum.Contracts.Comunicacion;

/// <summary>
/// API del módulo Comunicacion (rutas bajo /api/comunicacion). La web ya la registra (por reflexión de [QuorumApi]): el módulo solo agrega
/// métodos acá y sus DTOs en esta carpeta.
/// </summary>
[QuorumApi]
public interface IComunicacionApi
{
	[Get("/api/comunicacion/channels")]
	Task<IReadOnlyList<ChannelDto>> ChannelsAsync([Query] bool includeArchived = false, CancellationToken cancellationToken = default);

	[Get("/api/comunicacion/channels/{id}")]
	Task<ChannelDto> ChannelAsync(Guid id, CancellationToken cancellationToken = default);

	[Get("/api/comunicacion/channels/team/{teamId}")]
	Task<ChannelDto> TeamChannelAsync(Guid teamId, CancellationToken cancellationToken = default);

	[Get("/api/comunicacion/channels/project/{projectId}")]
	Task<ChannelDto> ProjectChannelAsync(Guid projectId, CancellationToken cancellationToken = default);

	[Post("/api/comunicacion/channels/{id}/read")]
	Task MarkChannelReadAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/comunicacion/channels/{id}/archive")]
	Task<ChannelDto> ArchiveChannelAsync(Guid id, [Query] bool archived = true, CancellationToken cancellationToken = default);

	[Get("/api/comunicacion/channels/{id}/members")]
	Task<ChannelMembersDto> MembersAsync(Guid id, [Query] int take = 30, CancellationToken cancellationToken = default);

	[Get("/api/comunicacion/feed")]
	Task<PagedResult<PostDto>> FeedAsync([Query] FeedQuery query, CancellationToken cancellationToken = default);

	[Get("/api/comunicacion/pinned")]
	Task<IReadOnlyList<PostDto>> PinnedAsync([Query] Guid? channelId = null, CancellationToken cancellationToken = default);

	[Get("/api/comunicacion/posts/{id}")]
	Task<PostDto> PostAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/comunicacion/posts")]
	Task<PostDto> CreatePostAsync([Body] CreatePostRequest request, CancellationToken cancellationToken = default);

	[Put("/api/comunicacion/posts/{id}")]
	Task<PostDto> UpdatePostAsync(Guid id, [Body] UpdatePostRequest request, CancellationToken cancellationToken = default);

	[Delete("/api/comunicacion/posts/{id}")]
	Task DeletePostAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/comunicacion/posts/{id}/pin")]
	Task<PostDto> PinPostAsync(Guid id, [Body] PinPostRequest request, CancellationToken cancellationToken = default);

	[Post("/api/comunicacion/posts/{id}/reactions")]
	Task<IReadOnlyList<ReactionSummaryDto>> TogglePostReactionAsync(Guid id, [Body] ToggleReactionRequest request, CancellationToken cancellationToken = default);

	[Get("/api/comunicacion/posts/{id}/comments")]
	Task<IReadOnlyList<CommentDto>> CommentsAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/comunicacion/posts/{id}/comments")]
	Task<CommentDto> CreateCommentAsync(Guid id, [Body] CreateCommentRequest request, CancellationToken cancellationToken = default);

	[Put("/api/comunicacion/comments/{id}")]
	Task<CommentDto> UpdateCommentAsync(Guid id, [Body] UpdateCommentRequest request, CancellationToken cancellationToken = default);

	[Delete("/api/comunicacion/comments/{id}")]
	Task DeleteCommentAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/comunicacion/comments/{id}/reactions")]
	Task<IReadOnlyList<ReactionSummaryDto>> ToggleCommentReactionAsync(Guid id, [Body] ToggleReactionRequest request, CancellationToken cancellationToken = default);

	[Multipart]
	[Post("/api/comunicacion/attachments")]
	Task<AttachmentDto> UploadAttachmentAsync([AliasAs("file")] StreamPart file, CancellationToken cancellationToken = default);

	[Get("/api/comunicacion/attachments/{fileId}")]
	Task<HttpResponseMessage> DownloadAttachmentAsync(Guid fileId, CancellationToken cancellationToken = default);

	[Get("/api/comunicacion/mentions/candidates")]
	Task<IReadOnlyList<MentionCandidateDto>> MentionCandidatesAsync([Query] Guid? channelId, [Query] string? search, CancellationToken cancellationToken = default);

	[Get("/api/comunicacion/preferences")]
	Task<NotificationPreferencesDto> PreferencesAsync(CancellationToken cancellationToken = default);

	[Put("/api/comunicacion/preferences")]
	Task<NotificationPreferencesDto> UpdatePreferencesAsync([Body] NotificationPreferencesDto request, CancellationToken cancellationToken = default);
}
