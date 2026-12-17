using Microsoft.AspNetCore.Authorization;
using Quorum.Contracts.Communication;
using Quorum.Model.Communication;
using Quorum.Services.Communication;

namespace Quorum.Api.Controllers.Communication;

/// <summary>
/// Wall under /api/communication: HR announcements (Wall.Announce publishes, pins, edits, removes and exports; everybody reads, comments and
/// answers the forms) and team walls (the lead publishes, the members read and comment). Reading only needs a session: the services apply
/// the visibility of each channel. Commenting and reacting need Wall.Post; archiving team channels Wall.Moderate.
/// </summary>
[Route("api/communication")]
[Authorize]
public sealed class CommunicationController(IChannelService channels, IWallService wall, IAttachmentService attachments) : QuorumControllerBase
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

	[HttpPost("channels/{id:guid}/read")]
	public async Task<IActionResult> MarkRead(Guid id, CancellationToken cancellationToken)
	{
		await channels.MarkReadAsync(id, cancellationToken);
		return NoContent();
	}

	[HttpPost("channels/{id:guid}/archive")]
	[HasPermission(QuorumPermissions.Wall.Moderate)]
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
	public async Task<ActionResult<FeedPageDto>> Feed([FromQuery] FeedQuery query, CancellationToken cancellationToken) =>
		Ok(await wall.FeedAsync(query, cancellationToken));

	[HttpGet("pinned")]
	public async Task<ActionResult<IReadOnlyList<PostDto>>> Pinned([FromQuery] Guid? channelId, CancellationToken cancellationToken) =>
		Ok(await wall.PinnedAsync(channelId, cancellationToken));

	[HttpGet("posts/{id:guid}")]
	public async Task<ActionResult<PostDto>> Post(Guid id, CancellationToken cancellationToken) =>
		Ok(await wall.GetPostAsync(id, cancellationToken));

	[HttpPost("posts")]
	public async Task<ActionResult<PostDto>> CreatePost(CreatePostRequest request, CancellationToken cancellationToken) =>
		Ok(await wall.CreatePostAsync(request, cancellationToken));

	[HttpPut("posts/{id:guid}")]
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

	[HttpPut("posts/{id:guid}/form-response")]
	[HasPermission(QuorumPermissions.Wall.Post)]
	public async Task<ActionResult<PostDto>> SubmitFormResponse(Guid id, SubmitFormResponseRequest request, CancellationToken cancellationToken) =>
		Ok(await wall.SubmitFormResponseAsync(id, request, cancellationToken));

	[HttpGet("posts/{id:guid}/export")]
	[HasPermission(QuorumPermissions.Wall.Announce)]
	public async Task<IActionResult> Export(Guid id, CancellationToken cancellationToken)
	{
		var file = await wall.ExportAsync(id, cancellationToken);
		return File(file.Content, file.ContentType, file.FileName);
	}

	[HttpPost("posts/{id:guid}/reactions")]
	[HasPermission(QuorumPermissions.Wall.Post)]
	public async Task<ActionResult<IReadOnlyList<ReactionSummaryDto>>> TogglePostReaction(Guid id, ToggleReactionRequest request, CancellationToken cancellationToken) =>
		Ok(await wall.ToggleReactionAsync(ContentTargetType.Post, id, request.Emoji, cancellationToken));

	// ------------------------------------------------------------------ comments

	[HttpGet("posts/{id:guid}/comments")]
	public async Task<ActionResult<IReadOnlyList<CommentDto>>> Comments(Guid id, CancellationToken cancellationToken) =>
		Ok(await wall.CommentsAsync(id, cancellationToken));

	[HttpPost("posts/{id:guid}/comments")]
	[HasPermission(QuorumPermissions.Wall.Post)]
	public async Task<ActionResult<CommentDto>> CreateComment(Guid id, CreateCommentRequest request, CancellationToken cancellationToken) =>
		Ok(await wall.CreateCommentAsync(id, request, cancellationToken));

	[HttpPut("comments/{id:guid}")]
	[HasPermission(QuorumPermissions.Wall.Post)]
	public async Task<ActionResult<CommentDto>> UpdateComment(Guid id, UpdateCommentRequest request, CancellationToken cancellationToken) =>
		Ok(await wall.UpdateCommentAsync(id, request, cancellationToken));

	[HttpDelete("comments/{id:guid}")]
	public async Task<IActionResult> DeleteComment(Guid id, CancellationToken cancellationToken)
	{
		await wall.DeleteCommentAsync(id, cancellationToken);
		return NoContent();
	}

	[HttpPost("comments/{id:guid}/reactions")]
	[HasPermission(QuorumPermissions.Wall.Post)]
	public async Task<ActionResult<IReadOnlyList<ReactionSummaryDto>>> ToggleCommentReaction(Guid id, ToggleReactionRequest request, CancellationToken cancellationToken) =>
		Ok(await wall.ToggleReactionAsync(ContentTargetType.Comment, id, request.Emoji, cancellationToken));

	// ------------------------------------------------------------------ attachments

	[HttpPost("attachments")]
	[HasPermission(QuorumPermissions.Wall.Post)]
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

/// <summary>Notification preferences of the current user (page /profile/notifications).</summary>
[Route("api/communication/preferences")]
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
