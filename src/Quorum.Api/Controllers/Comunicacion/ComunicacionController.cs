using Microsoft.AspNetCore.Authorization;
using Quorum.Contracts.Comun;
using Quorum.Contracts.Comunicacion;
using Quorum.Model.Comunicacion;
using Quorum.Services.Comunicacion;

namespace Quorum.Api.Controllers.Comunicacion;

/// <summary>
/// Wall (forum): channels, feed, posts, comments, reactions and attachments under /api/comunicacion. Reading only needs a session (the
/// channel visibility is applied by the services); publishing, commenting and reacting need Muro.Publicar; announcements Muro.Anunciar;
/// archiving channels and deleting posts of others Muro.Moderar.
/// </summary>
[Route("api/comunicacion")]
[Authorize]
public sealed class ComunicacionController(IChannelService channels, IWallService wall, IAttachmentService attachments) : QuorumControllerBase
{
	// ------------------------------------------------------------------ channels

	[HttpGet("channels")]
	public async Task<ActionResult<IReadOnlyList<ChannelDto>>> Channels([FromQuery] bool includeArchived = false, CancellationToken cancellationToken = default) =>
		Ok(await channels.ListAsync(includeArchived, cancellationToken));

	[HttpGet("channels/{id:guid}")]
	public async Task<ActionResult<ChannelDto>> Channel(Guid id, CancellationToken cancellationToken) =>
		Ok(await channels.GetAsync(id, cancellationToken));

	[HttpGet("channels/team/{teamId:guid}")]
	public async Task<ActionResult<ChannelDto>> TeamChannel(Guid teamId, CancellationToken cancellationToken) =>
		Ok(await channels.TeamChannelAsync(teamId, cancellationToken));

	[HttpGet("channels/project/{projectId:guid}")]
	public async Task<ActionResult<ChannelDto>> ProjectChannel(Guid projectId, CancellationToken cancellationToken) =>
		Ok(await channels.ProjectChannelAsync(projectId, cancellationToken));

	[HttpPost("channels/{id:guid}/read")]
	public async Task<IActionResult> MarkRead(Guid id, CancellationToken cancellationToken)
	{
		await channels.MarkReadAsync(id, cancellationToken);
		return NoContent();
	}

	[HttpPost("channels/{id:guid}/archive")]
	[HasPermission(QuorumPermissions.Muro.Moderar)]
	public async Task<ActionResult<ChannelDto>> Archive(Guid id, [FromQuery] bool archived = true, CancellationToken cancellationToken = default) =>
		Ok(await channels.SetArchivedAsync(id, archived, cancellationToken));

	[HttpGet("channels/{id:guid}/members")]
	public async Task<ActionResult<ChannelMembersDto>> Members(Guid id, [FromQuery] int take = 30, CancellationToken cancellationToken = default) =>
		Ok(await channels.MembersAsync(id, take, cancellationToken));

	[HttpGet("mentions/candidates")]
	public async Task<ActionResult<IReadOnlyList<MentionCandidateDto>>> MentionCandidates([FromQuery] Guid? channelId, [FromQuery] string? search, CancellationToken cancellationToken) =>
		Ok(await channels.MentionCandidatesAsync(channelId, search, cancellationToken));

	// ------------------------------------------------------------------ feed and posts

	[HttpGet("feed")]
	public async Task<ActionResult<PagedResult<PostDto>>> Feed([FromQuery] FeedQuery query, CancellationToken cancellationToken) =>
		Ok(await wall.FeedAsync(query, cancellationToken));

	[HttpGet("pinned")]
	public async Task<ActionResult<IReadOnlyList<PostDto>>> Pinned([FromQuery] Guid? channelId, CancellationToken cancellationToken) =>
		Ok(await wall.PinnedAsync(channelId, cancellationToken));

	[HttpGet("posts/{id:guid}")]
	public async Task<ActionResult<PostDto>> Post(Guid id, CancellationToken cancellationToken) =>
		Ok(await wall.GetPostAsync(id, cancellationToken));

	[HttpPost("posts")]
	[HasPermission(QuorumPermissions.Muro.Publicar)]
	public async Task<ActionResult<PostDto>> CreatePost(CreatePostRequest request, CancellationToken cancellationToken) =>
		Ok(await wall.CreatePostAsync(request, cancellationToken));

	[HttpPut("posts/{id:guid}")]
	[HasPermission(QuorumPermissions.Muro.Publicar)]
	public async Task<ActionResult<PostDto>> UpdatePost(Guid id, UpdatePostRequest request, CancellationToken cancellationToken) =>
		Ok(await wall.UpdatePostAsync(id, request, cancellationToken));

	[HttpDelete("posts/{id:guid}")]
	public async Task<IActionResult> DeletePost(Guid id, CancellationToken cancellationToken)
	{
		await wall.DeletePostAsync(id, cancellationToken);
		return NoContent();
	}

	[HttpPost("posts/{id:guid}/pin")]
	public async Task<ActionResult<PostDto>> Pin(Guid id, PinPostRequest request, CancellationToken cancellationToken) =>
		Ok(await wall.PinPostAsync(id, request.IsPinned, cancellationToken));

	[HttpPost("posts/{id:guid}/reactions")]
	[HasPermission(QuorumPermissions.Muro.Publicar)]
	public async Task<ActionResult<IReadOnlyList<ReactionSummaryDto>>> TogglePostReaction(Guid id, ToggleReactionRequest request, CancellationToken cancellationToken) =>
		Ok(await wall.ToggleReactionAsync(ContentTargetType.Post, id, request.Emoji, cancellationToken));

	// ------------------------------------------------------------------ comments

	[HttpGet("posts/{id:guid}/comments")]
	public async Task<ActionResult<IReadOnlyList<CommentDto>>> Comments(Guid id, CancellationToken cancellationToken) =>
		Ok(await wall.CommentsAsync(id, cancellationToken));

	[HttpPost("posts/{id:guid}/comments")]
	[HasPermission(QuorumPermissions.Muro.Publicar)]
	public async Task<ActionResult<CommentDto>> CreateComment(Guid id, CreateCommentRequest request, CancellationToken cancellationToken) =>
		Ok(await wall.CreateCommentAsync(id, request, cancellationToken));

	[HttpPut("comments/{id:guid}")]
	[HasPermission(QuorumPermissions.Muro.Publicar)]
	public async Task<ActionResult<CommentDto>> UpdateComment(Guid id, UpdateCommentRequest request, CancellationToken cancellationToken) =>
		Ok(await wall.UpdateCommentAsync(id, request, cancellationToken));

	[HttpDelete("comments/{id:guid}")]
	public async Task<IActionResult> DeleteComment(Guid id, CancellationToken cancellationToken)
	{
		await wall.DeleteCommentAsync(id, cancellationToken);
		return NoContent();
	}

	[HttpPost("comments/{id:guid}/reactions")]
	[HasPermission(QuorumPermissions.Muro.Publicar)]
	public async Task<ActionResult<IReadOnlyList<ReactionSummaryDto>>> ToggleCommentReaction(Guid id, ToggleReactionRequest request, CancellationToken cancellationToken) =>
		Ok(await wall.ToggleReactionAsync(ContentTargetType.Comment, id, request.Emoji, cancellationToken));

	// ------------------------------------------------------------------ attachments

	[HttpPost("attachments")]
	[HasPermission(QuorumPermissions.Muro.Publicar)]
	[RequestSizeLimit(WallLimits.MaxAttachmentBytes + 1024 * 1024)]
	[RequestFormLimits(MultipartBodyLengthLimit = WallLimits.MaxAttachmentBytes + 1024 * 1024)]
	public async Task<ActionResult<AttachmentDto>> Upload(IFormFile file, CancellationToken cancellationToken)
	{
		await using var stream = file.OpenReadStream();
		return Ok(await attachments.UploadAsync(file.FileName, file.ContentType, stream, file.Length, cancellationToken));
	}

	[HttpGet("attachments/{fileId:guid}")]
	public async Task<IActionResult> Download(Guid fileId, CancellationToken cancellationToken)
	{
		var content = await attachments.DownloadAsync(fileId, cancellationToken);
		Response.Headers.CacheControl = "private, max-age=3600";
		if (content.Inline)
		{
			var disposition = new Microsoft.Net.Http.Headers.ContentDispositionHeaderValue("inline");
			disposition.SetHttpFileName(content.Name);
			Response.Headers.ContentDisposition = disposition.ToString();
			return File(content.Content, content.ContentType);
		}
		return File(content.Content, content.ContentType, content.Name);
	}
}

/// <summary>Notification preferences of the current user (page /perfil/notificaciones).</summary>
[Route("api/comunicacion/preferences")]
[Authorize]
public sealed class NotificationPreferencesController(INotificationPreferencesService preferences) : QuorumControllerBase
{
	[HttpGet]
	public async Task<ActionResult<NotificationPreferencesDto>> Get(CancellationToken cancellationToken) =>
		Ok(await preferences.GetAsync(cancellationToken));

	[HttpPut]
	public async Task<ActionResult<NotificationPreferencesDto>> Update(NotificationPreferencesDto request, CancellationToken cancellationToken) =>
		Ok(await preferences.UpdateAsync(request, cancellationToken));
}
