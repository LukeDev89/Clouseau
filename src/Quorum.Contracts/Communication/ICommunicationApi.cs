using Quorum.Contracts.Common;
using Refit;

namespace Quorum.Contracts.Communication;

/// <summary>
/// API of the Communication module (routes under /api/communication). The web already registers it (by reflection of [QuorumApi]): the module
/// only adds methods here and its DTOs in this folder.
/// </summary>
[QuorumApi]
public interface ICommunicationApi
{
	[Get("/api/communication/channels")]
	Task<IReadOnlyList<ChannelDto>> ChannelsAsync([Query] bool includeArchived = false, CancellationToken cancellationToken = default);

	[Get("/api/communication/channels/{id}")]
	Task<ChannelDto> ChannelAsync(Guid id, CancellationToken cancellationToken = default);

	[Get("/api/communication/channels/team/{teamId}")]
	Task<ChannelDto> TeamChannelAsync(Guid teamId, CancellationToken cancellationToken = default);

	[Post("/api/communication/channels/{id}/read")]
	Task MarkChannelReadAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/communication/channels/{id}/archive")]
	Task<ChannelDto> ArchiveChannelAsync(Guid id, [Query] bool archived = true, CancellationToken cancellationToken = default);

	[Get("/api/communication/channels/{id}/members")]
	Task<ChannelMembersDto> MembersAsync(Guid id, [Query] int take = 30, CancellationToken cancellationToken = default);

	[Get("/api/communication/feed")]
	Task<FeedPageDto> FeedAsync([Query] FeedQuery query, CancellationToken cancellationToken = default);

	[Get("/api/communication/pinned")]
	Task<IReadOnlyList<PostDto>> PinnedAsync([Query] Guid? channelId = null, CancellationToken cancellationToken = default);

	[Get("/api/communication/posts/{id}")]
	Task<PostDto> PostAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/communication/posts")]
	Task<PostDto> CreatePostAsync([Body] CreatePostRequest request, CancellationToken cancellationToken = default);

	[Put("/api/communication/posts/{id}")]
	Task<PostDto> UpdatePostAsync(Guid id, [Body] UpdatePostRequest request, CancellationToken cancellationToken = default);

	[Delete("/api/communication/posts/{id}")]
	Task DeletePostAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/communication/posts/{id}/pin")]
	Task<PostDto> PinPostAsync(Guid id, [Body] PinPostRequest request, CancellationToken cancellationToken = default);

	[Post("/api/communication/posts/{id}/reactions")]
	Task<IReadOnlyList<ReactionSummaryDto>> TogglePostReactionAsync(Guid id, [Body] ToggleReactionRequest request, CancellationToken cancellationToken = default);

	[Put("/api/communication/posts/{id}/form-response")]
	Task<PostDto> SubmitFormResponseAsync(Guid id, [Body] SubmitFormResponseRequest request, CancellationToken cancellationToken = default);

	/// <summary>Excel with who commented (and what) and the answers to the form. Only HR (Wall.Announce).</summary>
	[Get("/api/communication/posts/{id}/export")]
	Task<HttpContent> ExportPostAsync(Guid id, CancellationToken cancellationToken = default);

	[Get("/api/communication/posts/{id}/comments")]
	Task<IReadOnlyList<CommentDto>> CommentsAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/communication/posts/{id}/comments")]
	Task<CommentDto> CreateCommentAsync(Guid id, [Body] CreateCommentRequest request, CancellationToken cancellationToken = default);

	[Put("/api/communication/comments/{id}")]
	Task<CommentDto> UpdateCommentAsync(Guid id, [Body] UpdateCommentRequest request, CancellationToken cancellationToken = default);

	[Delete("/api/communication/comments/{id}")]
	Task DeleteCommentAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/communication/comments/{id}/reactions")]
	Task<IReadOnlyList<ReactionSummaryDto>> ToggleCommentReactionAsync(Guid id, [Body] ToggleReactionRequest request, CancellationToken cancellationToken = default);

	[Multipart]
	[Post("/api/communication/attachments")]
	Task<AttachmentDto> UploadAttachmentAsync([AliasAs("file")] StreamPart file, CancellationToken cancellationToken = default);

	[Get("/api/communication/attachments/{fileId}")]
	Task<HttpResponseMessage> DownloadAttachmentAsync(Guid fileId, CancellationToken cancellationToken = default);

	[Get("/api/communication/mentions/candidates")]
	Task<IReadOnlyList<MentionCandidateDto>> MentionCandidatesAsync([Query] Guid? channelId, [Query] string? search, CancellationToken cancellationToken = default);

	[Get("/api/communication/preferences")]
	Task<NotificationPreferencesDto> PreferencesAsync(CancellationToken cancellationToken = default);

	[Put("/api/communication/preferences")]
	Task<NotificationPreferencesDto> UpdatePreferencesAsync([Body] NotificationPreferencesDto request, CancellationToken cancellationToken = default);
}
