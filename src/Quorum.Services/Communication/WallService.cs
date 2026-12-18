using Microsoft.Extensions.Logging;
using Quorum.Contracts.Communication;
using Quorum.Contracts.Errors;
using Quorum.Model.Communication;
using Quorum.Model.Security;
using Quorum.Model.Settings;
using Quorum.Services.Communication.Realtime;
using Quorum.Services.Notifications;
using Quorum.Services.Reports;
using Quorum.Services.Security;

namespace Quorum.Services.Communication;

/// <summary>
/// Posts, comments, reactions and forms of the wall: HR announcements (everybody reads, comments and answers) and team walls (the lead
/// publishes, the members read and comment). Every operation checks the visibility of the channel here, not only in the web.
/// </summary>
public interface IWallService
{
	Task<FeedPageDto> FeedAsync(FeedQuery query, CancellationToken cancellationToken = default);
	Task<IReadOnlyList<PostDto>> PinnedAsync(Guid? channelId, CancellationToken cancellationToken = default);
	Task<PostDto> GetPostAsync(Guid postId, CancellationToken cancellationToken = default);
	Task<PostDto> CreatePostAsync(CreatePostRequest request, CancellationToken cancellationToken = default);
	Task<PostDto> UpdatePostAsync(Guid postId, UpdatePostRequest request, CancellationToken cancellationToken = default);
	Task DeletePostAsync(Guid postId, CancellationToken cancellationToken = default);
	Task<PostDto> PinPostAsync(Guid postId, bool pinned, CancellationToken cancellationToken = default);
	Task<PostDto> SubmitFormResponseAsync(Guid postId, SubmitFormResponseRequest request, CancellationToken cancellationToken = default);
	Task<ReportFile> ExportAsync(Guid postId, CancellationToken cancellationToken = default);
	Task<IReadOnlyList<ReactionSummaryDto>> ToggleReactionAsync(ContentTargetType targetType, Guid targetId, string emoji, CancellationToken cancellationToken = default);
	Task<IReadOnlyList<CommentDto>> CommentsAsync(Guid postId, CancellationToken cancellationToken = default);
	Task<CommentDto> CreateCommentAsync(Guid postId, CreateCommentRequest request, CancellationToken cancellationToken = default);
	Task<CommentDto> UpdateCommentAsync(Guid commentId, UpdateCommentRequest request, CancellationToken cancellationToken = default);
	Task DeleteCommentAsync(Guid commentId, CancellationToken cancellationToken = default);
}

public sealed class WallService(
	QuorumDbContext db,
	IWallAccess access,
	INotifier notifier,
	IWallRealtime realtime,
	IAuditLogger audit,
	TimeProvider clock,
	ILogger<WallService> logger) : IWallService
{
	public async Task<FeedPageDto> FeedAsync(FeedQuery query, CancellationToken cancellationToken = default)
	{
		var viewer = await access.CurrentAsync(cancellationToken);
		// The pinned announcements come apart (on top of the wall).
		var posts = db.Set<Post>().AsNoTracking().Where(p => p.DeletedAt == null && !p.IsPinned);
		if (query.ChannelId is { } channelId)
		{
			await access.VisibleChannelAsync(viewer, channelId, cancellationToken);
			posts = posts.Where(p => p.ChannelId == channelId);
		}
		else
		{
			var visible = access.VisibleChannels(viewer).Where(c => !c.IsArchived).Select(c => c.Id);
			posts = posts.Where(p => visible.Contains(p.ChannelId));
		}

		var since = WallFeedRules.RecentSince(clock.GetUtcNow());
		var window = query.IncludeHistory ? posts : posts.Where(p => p.CreatedAt >= since);
		var total = await window.CountAsync(cancellationToken);
		var hasOlder = !query.IncludeHistory && await posts.AnyAsync(p => p.CreatedAt < since, cancellationToken);
		var items = await WithChannel(window).OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id)
			.Skip(Math.Max(0, query.Skip)).Take(Math.Clamp(query.PageSize, 1, FeedQuery.MaxPageSize)).ToListAsync(cancellationToken);
		return new FeedPageDto(await ToDtosAsync(viewer, items, cancellationToken), total, hasOlder);
	}

	public async Task<IReadOnlyList<PostDto>> PinnedAsync(Guid? channelId, CancellationToken cancellationToken = default)
	{
		var viewer = await access.CurrentAsync(cancellationToken);
		var posts = db.Set<Post>().AsNoTracking().Where(p => p.DeletedAt == null && p.IsPinned && p.Channel.Kind == ChannelKind.Announcements);
		if (channelId is { } id)
		{
			await access.VisibleChannelAsync(viewer, id, cancellationToken);
			posts = posts.Where(p => p.ChannelId == id);
		}
		var items = await WithChannel(posts).OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id).Take(WallFeedRules.MaxPinned).ToListAsync(cancellationToken);
		return await ToDtosAsync(viewer, items, cancellationToken);
	}

	public async Task<PostDto> GetPostAsync(Guid postId, CancellationToken cancellationToken = default)
	{
		var viewer = await access.CurrentAsync(cancellationToken);
		var post = await VisiblePostAsync(viewer, postId, cancellationToken);
		return (await ToDtosAsync(viewer, [post], cancellationToken))[0];
	}

	public async Task<PostDto> CreatePostAsync(CreatePostRequest request, CancellationToken cancellationToken = default)
	{
		var viewer = await access.CurrentAsync(cancellationToken);
		var channel = await access.VisibleChannelAsync(viewer, request.ChannelId, cancellationToken);
		EnsureOpen(channel);
		var announcement = channel.Kind == ChannelKind.Announcements;
		if (announcement && !viewer.CanAnnounce)
			throw new ForbiddenException(ErrorCodes.Wall.AnnouncementNotAllowed);
		if (!ChannelRules.CanPost(viewer, channel.Kind, channel.TeamId, channel.IsArchived))
			throw new ForbiddenException(ErrorCodes.Wall.NotTeamLead);
		if (!announcement && (request.IsPinned || request.Questions.Count > 0))
			throw new ValidationRuleException(ErrorCodes.Wall.OnlyAnnouncements);

		var fileIds = request.AttachmentFileIds.Distinct().ToList();
		if (fileIds.Count > 0)
		{
			var usable = await db.Set<StoredFile>().Where(f => fileIds.Contains(f.Id) && f.CreatedBy == viewer.UserId)
				.Where(f => !db.Set<PostAttachment>().Any(a => a.FileId == f.Id)).CountAsync(cancellationToken);
			if (usable != fileIds.Count)
				throw new ValidationRuleException(ErrorCodes.Wall.AttachmentNotFound);
		}

		var post = new Post
		{
			ChannelId = channel.Id,
			AuthorUserId = viewer.UserId,
			Title = Clean(request.Title),
			Body = request.Body.Trim(),
			IsAnnouncement = announcement,
			IsPinned = announcement && request.IsPinned,
		};
		foreach (var fileId in fileIds)
			post.Attachments.Add(new PostAttachment { FileId = fileId });
		post.Questions.AddRange(FormRules.BuildQuestions(request.Questions));
		db.Add(post);
		await db.SaveChangesAsync(cancellationToken);
		await AfterPostCreatedAsync(channel, post, cancellationToken);
		return await GetPostAsync(post.Id, cancellationToken);
	}

	public async Task<PostDto> UpdatePostAsync(Guid postId, UpdatePostRequest request, CancellationToken cancellationToken = default)
	{
		var viewer = await access.CurrentAsync(cancellationToken);
		var post = await VisiblePostAsync(viewer, postId, cancellationToken, tracking: true);
		EnsureOpen(post.Channel);
		if (!ChannelRules.CanEdit(viewer, post.Channel.Kind, post.AuthorUserId, post.Channel.IsArchived))
			throw new ForbiddenException(ErrorCodes.Wall.NotAuthor);
		post.Title = Clean(request.Title);
		post.Body = request.Body.Trim();
		post.EditedAt = clock.GetUtcNow();

		if (request.Questions is { } questions)
		{
			if (post.Channel.Kind != ChannelKind.Announcements && questions.Count > 0)
				throw new ValidationRuleException(ErrorCodes.Wall.OnlyAnnouncements);
			var current = await db.Set<PostQuestion>().Where(q => q.PostId == post.Id).OrderBy(q => q.Position).ToListAsync(cancellationToken);
			if (!FormRules.SameQuestions(current, questions))
			{
				if (await db.Set<PostFormResponse>().AnyAsync(r => r.PostId == post.Id, cancellationToken))
					throw new QuorumException(ErrorCodes.Wall.FormHasResponses);
				db.RemoveRange(current);
				foreach (var question in FormRules.BuildQuestions(questions))
				{
					question.PostId = post.Id;
					db.Add(question);
				}
			}
		}

		await db.SaveChangesAsync(cancellationToken);
		var mentioned = await SaveMentionsAsync(post.Channel, post.Body, viewer.UserId, ContentTargetType.Post, post.Id, cancellationToken);
		await NotifyMentionsAsync(mentioned, post.Channel, post.Id, post.Body, cancellationToken);
		await realtime.PublishAsync(RealtimeHub.PostChanged, new WallEvent(post.ChannelId, post.Id));
		return await GetPostAsync(post.Id, cancellationToken);
	}

	public async Task DeletePostAsync(Guid postId, CancellationToken cancellationToken = default)
	{
		var viewer = await access.CurrentAsync(cancellationToken);
		var post = await VisiblePostAsync(viewer, postId, cancellationToken, tracking: true);
		if (!ChannelRules.CanDelete(viewer, post.Channel.Kind, post.Channel.TeamId, post.AuthorUserId))
			throw new ForbiddenException(ErrorCodes.Wall.NotAuthor);
		var own = post.AuthorUserId == viewer.UserId;
		post.DeletedAt = clock.GetUtcNow();
		post.IsPinned = false;
		await db.SaveChangesAsync(cancellationToken);
		if (post.Channel.Kind == ChannelKind.Announcements)
			await audit.LogAsync(WallAuditActions.AnnouncementRemoved, nameof(Post), post.Id.ToString(), new { post.Title }, cancellationToken);
		else if (!own)
			await audit.LogAsync(WallAuditActions.PostDeletedByModerator, nameof(Post), post.Id.ToString(), new { post.ChannelId, post.AuthorUserId }, cancellationToken);
		await realtime.PublishAsync(RealtimeHub.PostDeleted, new WallEvent(post.ChannelId, post.Id), announceActivity: true);
	}

	public async Task<PostDto> PinPostAsync(Guid postId, bool pinned, CancellationToken cancellationToken = default)
	{
		var viewer = await access.CurrentAsync(cancellationToken);
		var post = await VisiblePostAsync(viewer, postId, cancellationToken, tracking: true);
		if (!ChannelRules.CanPin(viewer, post.Channel.Kind))
			throw new ForbiddenException();
		if (post.IsPinned != pinned)
		{
			post.IsPinned = pinned;
			await db.SaveChangesAsync(cancellationToken);
			await realtime.PublishAsync(RealtimeHub.PostChanged, new WallEvent(post.ChannelId, post.Id));
		}
		return await GetPostAsync(post.Id, cancellationToken);
	}

	public async Task<PostDto> SubmitFormResponseAsync(Guid postId, SubmitFormResponseRequest request, CancellationToken cancellationToken = default)
	{
		var viewer = await access.CurrentAsync(cancellationToken);
		var post = await VisiblePostAsync(viewer, postId, cancellationToken);
		EnsureOpen(post.Channel);
		if (!ChannelRules.CanComment(viewer, post.Channel.Kind, post.Channel.TeamId, post.Channel.IsArchived))
			throw new ForbiddenException();
		var questions = await db.Set<PostQuestion>().AsNoTracking().Where(q => q.PostId == post.Id).OrderBy(q => q.Position).ToListAsync(cancellationToken);
		if (questions.Count == 0)
			throw new ValidationRuleException(ErrorCodes.Wall.NoForm);
		var answers = FormRules.Validate(questions, request.Answers);

		var response = await db.Set<PostFormResponse>().Include(r => r.Answers)
			.FirstOrDefaultAsync(r => r.PostId == post.Id && r.UserId == viewer.UserId, cancellationToken);
		if (response is null)
		{
			response = new PostFormResponse { PostId = post.Id, UserId = viewer.UserId };
			db.Add(response);
		}
		else
		{
			db.RemoveRange(response.Answers);
			response.Answers.Clear();
			response.EditedAt = clock.GetUtcNow();
		}
		foreach (var answer in answers)
			response.Answers.Add(new PostFormAnswer { QuestionId = answer.QuestionId, Text = answer.Text, Options = answer.Options.ToList() });
		await db.SaveChangesAsync(cancellationToken);
		await realtime.PublishAsync(RealtimeHub.PostChanged, new WallEvent(post.ChannelId, post.Id));
		return await GetPostAsync(post.Id, cancellationToken);
	}

	public async Task<ReportFile> ExportAsync(Guid postId, CancellationToken cancellationToken = default)
	{
		var viewer = await access.CurrentAsync(cancellationToken);
		var post = await VisiblePostAsync(viewer, postId, cancellationToken);
		if (!ChannelRules.CanExport(viewer, post.Channel.Kind))
			throw new ForbiddenException();

		var comments = await db.Set<Comment>().AsNoTracking().Where(c => c.PostId == post.Id && c.DeletedAt == null)
			.OrderBy(c => c.CreatedAt).ThenBy(c => c.Id)
			.Select(c => new WallExport.CommentRow(
				c.AuthorUser.Person != null ? c.AuthorUser.Person.FirstName + " " + c.AuthorUser.Person.LastName : c.AuthorUser.DisplayName,
				c.AuthorUser.UserName, c.AuthorUser.Email, c.CreatedAt, c.EditedAt, c.Body,
				c.ParentComment != null ? c.ParentComment.AuthorUser.DisplayName : null))
			.ToListAsync(cancellationToken);
		var questions = await db.Set<PostQuestion>().AsNoTracking().Where(q => q.PostId == post.Id).OrderBy(q => q.Position).ToListAsync(cancellationToken);
		var responses = (await db.Set<PostFormResponse>().AsNoTracking().Where(r => r.PostId == post.Id)
				.OrderBy(r => r.CreatedAt).ThenBy(r => r.Id)
				.Select(r => new
				{
					Person = r.User.Person != null ? r.User.Person.FirstName + " " + r.User.Person.LastName : r.User.DisplayName,
					r.User.UserName,
					r.User.Email,
					r.CreatedAt,
					r.EditedAt,
					Answers = r.Answers.Select(a => new { a.QuestionId, a.Text, a.Options }).ToList(),
				})
				.ToListAsync(cancellationToken))
			.Select(r => new WallExport.ResponseRow(r.Person, r.UserName, r.Email, r.CreatedAt, r.EditedAt,
				r.Answers.Select(a => new WallExport.AnswerRow(a.QuestionId, a.Text, a.Options)).ToList()))
			.ToList();

		var file = WallExport.Build(post.Title ?? SafeMarkdown.ToPlainText(post.Body, 80), post.CreatedAt, comments, questions, responses);
		await audit.LogAsync(WallAuditActions.FormExported, nameof(Post), post.Id.ToString(), new { Comments = comments.Count, Responses = responses.Count }, cancellationToken);
		return file;
	}

	public async Task<IReadOnlyList<ReactionSummaryDto>> ToggleReactionAsync(ContentTargetType targetType, Guid targetId, string emoji, CancellationToken cancellationToken = default)
	{
		var viewer = await access.CurrentAsync(cancellationToken);
		emoji = emoji.Trim();
		if (!ReactionRules.IsValidEmoji(emoji))
			throw new ValidationRuleException(ErrorCodes.Wall.InvalidEmoji);
		Channel channel;
		Guid postId;
		if (targetType == ContentTargetType.Post)
		{
			var post = await VisiblePostAsync(viewer, targetId, cancellationToken);
			(channel, postId) = (post.Channel, post.Id);
		}
		else
		{
			var comment = await VisibleCommentAsync(viewer, targetId, cancellationToken);
			(channel, postId) = (comment.Post.Channel, comment.PostId);
		}
		EnsureOpen(channel);
		if (!ChannelRules.CanComment(viewer, channel.Kind, channel.TeamId, channel.IsArchived))
			throw new ForbiddenException();

		var existing = await db.Set<Reaction>().FirstOrDefaultAsync(r => r.TargetType == targetType && r.TargetId == targetId && r.UserId == viewer.UserId && r.Emoji == emoji, cancellationToken);
		if (existing is null)
			db.Add(new Reaction { TargetType = targetType, TargetId = targetId, UserId = viewer.UserId, Emoji = emoji });
		else
			db.Remove(existing);
		try
		{
			await db.SaveChangesAsync(cancellationToken);
		}
		catch (DbUpdateException)
		{
			// Double click: the other request already toggled it.
			db.ChangeTracker.Clear();
		}
		await realtime.PublishAsync(RealtimeHub.ReactionsChanged, new WallEvent(channel.Id, postId, targetType == ContentTargetType.Comment ? targetId : null));
		return (await ReactionsAsync(targetType, [targetId], viewer.UserId, cancellationToken)).GetValueOrDefault(targetId) ?? [];
	}

	public async Task<IReadOnlyList<CommentDto>> CommentsAsync(Guid postId, CancellationToken cancellationToken = default)
	{
		var viewer = await access.CurrentAsync(cancellationToken);
		var post = await VisiblePostAsync(viewer, postId, cancellationToken);
		var rows = await db.Set<Comment>().AsNoTracking().Include(c => c.AuthorUser).Where(c => c.PostId == postId)
			.OrderBy(c => c.CreatedAt).ThenBy(c => c.Id).ToListAsync(cancellationToken);
		var reactions = await ReactionsAsync(ContentTargetType.Comment, rows.Select(c => c.Id).ToList(), viewer.UserId, cancellationToken);
		return CommentTree.Build(rows, c => ToDto(viewer, post.Channel, c, reactions.GetValueOrDefault(c.Id) ?? [], []));
	}

	public async Task<CommentDto> CreateCommentAsync(Guid postId, CreateCommentRequest request, CancellationToken cancellationToken = default)
	{
		var viewer = await access.CurrentAsync(cancellationToken);
		var post = await VisiblePostAsync(viewer, postId, cancellationToken);
		EnsureOpen(post.Channel);
		if (!ChannelRules.CanComment(viewer, post.Channel.Kind, post.Channel.TeamId, post.Channel.IsArchived))
			throw new ForbiddenException();

		Comment? parent = null;
		if (request.ParentCommentId is { } parentId)
		{
			parent = await db.Set<Comment>().AsNoTracking().FirstOrDefaultAsync(c => c.Id == parentId && c.PostId == post.Id && c.DeletedAt == null, cancellationToken)
				?? throw new ValidationRuleException(ErrorCodes.Wall.InvalidParentComment);
			// Replies have a single level: answering a reply answers its thread.
			if (parent.ParentCommentId is { } rootId)
				parent = await db.Set<Comment>().AsNoTracking().FirstAsync(c => c.Id == rootId, cancellationToken);
		}

		var comment = new Comment { PostId = post.Id, ParentCommentId = parent?.Id, AuthorUserId = viewer.UserId, Body = request.Body.Trim() };
		db.Add(comment);
		await db.SaveChangesAsync(cancellationToken);

		var mentioned = await SaveMentionsAsync(post.Channel, comment.Body, viewer.UserId, ContentTargetType.Comment, comment.Id, cancellationToken);
		await NotifyMentionsAsync(mentioned, post.Channel, post.Id, comment.Body, cancellationToken);
		var author = await AuthorNameAsync(viewer.UserId, cancellationToken);
		var excerpt = SafeMarkdown.ToPlainText(comment.Body, 160);
		var link = WallRoutes.Post(post.ChannelId, post.Id);
		if (parent is not null && parent.AuthorUserId != viewer.UserId && !mentioned.Contains(parent.AuthorUserId))
			await notifier.NotifyAsync(parent.AuthorUserId, new NotificationMessage(WallNotificationKinds.Reply, $"{author} respondió tu comentario", excerpt, link), cancellationToken);
		if (post.AuthorUserId != viewer.UserId && !mentioned.Contains(post.AuthorUserId) && parent?.AuthorUserId != post.AuthorUserId)
			await notifier.NotifyAsync(post.AuthorUserId, new NotificationMessage(WallNotificationKinds.Comment, $"{author} comentó tu publicación", excerpt, link), cancellationToken);

		await realtime.PublishAsync(RealtimeHub.CommentsChanged, new WallEvent(post.ChannelId, post.Id, comment.Id));
		return await CommentDtoAsync(viewer, post.Channel, comment.Id, cancellationToken);
	}

	public async Task<CommentDto> UpdateCommentAsync(Guid commentId, UpdateCommentRequest request, CancellationToken cancellationToken = default)
	{
		var viewer = await access.CurrentAsync(cancellationToken);
		var comment = await VisibleCommentAsync(viewer, commentId, cancellationToken, tracking: true);
		EnsureOpen(comment.Post.Channel);
		if (comment.AuthorUserId != viewer.UserId)
			throw new ForbiddenException(ErrorCodes.Wall.NotAuthor);
		comment.Body = request.Body.Trim();
		comment.EditedAt = clock.GetUtcNow();
		await db.SaveChangesAsync(cancellationToken);
		var mentioned = await SaveMentionsAsync(comment.Post.Channel, comment.Body, viewer.UserId, ContentTargetType.Comment, comment.Id, cancellationToken);
		await NotifyMentionsAsync(mentioned, comment.Post.Channel, comment.PostId, comment.Body, cancellationToken);
		await realtime.PublishAsync(RealtimeHub.CommentsChanged, new WallEvent(comment.Post.ChannelId, comment.PostId, comment.Id));
		return await CommentDtoAsync(viewer, comment.Post.Channel, comment.Id, cancellationToken);
	}

	public async Task DeleteCommentAsync(Guid commentId, CancellationToken cancellationToken = default)
	{
		var viewer = await access.CurrentAsync(cancellationToken);
		var comment = await VisibleCommentAsync(viewer, commentId, cancellationToken, tracking: true);
		var channel = comment.Post.Channel;
		if (!ChannelRules.CanDeleteComment(viewer, channel.Kind, channel.TeamId, comment.AuthorUserId))
			throw new ForbiddenException(ErrorCodes.Wall.NotAuthor);
		var own = comment.AuthorUserId == viewer.UserId;
		comment.DeletedAt = clock.GetUtcNow();
		await db.SaveChangesAsync(cancellationToken);
		if (!own)
			await audit.LogAsync(WallAuditActions.CommentDeletedByModerator, nameof(Comment), comment.Id.ToString(), new { comment.PostId, comment.AuthorUserId }, cancellationToken);
		await realtime.PublishAsync(RealtimeHub.CommentsChanged, new WallEvent(comment.Post.ChannelId, comment.PostId, comment.Id));
	}

	// ---------------------------------------------------------------- internals

	private static IQueryable<Post> WithChannel(IQueryable<Post> posts) =>
		posts.Include(p => p.AuthorUser).Include(p => p.Channel).ThenInclude(c => c.Team);

	private static void EnsureOpen(Channel channel)
	{
		if (channel.IsArchived)
			throw new QuorumException(ErrorCodes.Wall.ChannelArchived);
	}

	private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

	private async Task<Post> VisiblePostAsync(WallViewer viewer, Guid postId, CancellationToken cancellationToken, bool tracking = false)
	{
		var query = WithChannel(db.Set<Post>());
		if (!tracking)
			query = query.AsNoTracking();
		var post = await query.FirstOrDefaultAsync(p => p.Id == postId && p.DeletedAt == null, cancellationToken)
			?? throw new NotFoundException();
		if (!ChannelRules.CanSee(viewer, post.Channel.Kind, post.Channel.TeamId))
			throw new ForbiddenException(ErrorCodes.Wall.ChannelNotVisible);
		return post;
	}

	private async Task<Comment> VisibleCommentAsync(WallViewer viewer, Guid commentId, CancellationToken cancellationToken, bool tracking = false)
	{
		var query = db.Set<Comment>().Include(c => c.AuthorUser).Include(c => c.Post).ThenInclude(p => p.Channel).AsQueryable();
		if (!tracking)
			query = query.AsNoTracking();
		var comment = await query.FirstOrDefaultAsync(c => c.Id == commentId && c.DeletedAt == null && c.Post.DeletedAt == null, cancellationToken)
			?? throw new NotFoundException();
		var channel = comment.Post.Channel;
		if (!ChannelRules.CanSee(viewer, channel.Kind, channel.TeamId))
			throw new ForbiddenException(ErrorCodes.Wall.ChannelNotVisible);
		return comment;
	}

	private async Task AfterPostCreatedAsync(Channel channel, Post post, CancellationToken cancellationToken)
	{
		var mentioned = await SaveMentionsAsync(channel, post.Body, post.AuthorUserId, ContentTargetType.Post, post.Id, cancellationToken);
		await NotifyMentionsAsync(mentioned, channel, post.Id, post.Body, cancellationToken, post.AuthorUserId);

		// Announcements reach the whole company; a team post, the team.
		var audience = await access.Audience(channel).Where(u => u.Id != post.AuthorUserId).Select(u => u.Id).ToListAsync(cancellationToken);
		var recipients = audience.Except(mentioned).ToList();
		var author = await AuthorNameAsync(post.AuthorUserId, cancellationToken);
		var title = post.Title ?? SafeMarkdown.ToPlainText(post.Body, 80);
		var link = WallRoutes.Post(channel.Id, post.Id);
		var message = channel.Kind == ChannelKind.Announcements
			? new NotificationMessage(WallNotificationKinds.Announcement, $"Nuevo anuncio: {title}", $"{author}: {SafeMarkdown.ToPlainText(post.Body, 160)}", link)
			: new NotificationMessage(WallNotificationKinds.TeamPost, $"{author} publicó en {channel.Team?.Name ?? channel.Name}", SafeMarkdown.ToPlainText(post.Body, 160), link);
		await notifier.NotifyAsync(recipients, message, cancellationToken);
		await realtime.PublishAsync(RealtimeHub.PostCreated, new WallEvent(channel.Id, post.Id), announceActivity: true);
	}

	/// <summary>Saves the new mentions of a text and returns who was newly mentioned (only users that can see the channel).</summary>
	private async Task<List<Guid>> SaveMentionsAsync(Channel channel, string body, Guid authorUserId, ContentTargetType targetType, Guid targetId, CancellationToken cancellationToken)
	{
		var names = MentionParser.Extract(body).Select(n => n.ToLowerInvariant()).ToList();
		if (names.Count == 0)
			return [];
		var users = await db.Set<User>().AsNoTracking().Where(u => u.IsActive && u.Id != authorUserId && names.Contains(u.UserName.ToLower()))
			.Select(u => u.Id).ToListAsync(cancellationToken);
		var already = await db.Set<Mention>().AsNoTracking().Where(m => m.TargetType == targetType && m.TargetId == targetId)
			.Select(m => m.MentionedUserId).ToListAsync(cancellationToken);
		var result = new List<Guid>();
		foreach (var userId in users.Except(already))
		{
			var viewer = await access.ForUserAsync(userId, cancellationToken);
			if (viewer is null || !ChannelRules.CanSee(viewer, channel.Kind, channel.TeamId))
				continue;
			db.Add(new Mention { TargetType = targetType, TargetId = targetId, MentionedUserId = userId });
			result.Add(userId);
		}
		if (result.Count > 0)
			await db.SaveChangesAsync(cancellationToken);
		return result;
	}

	private async Task NotifyMentionsAsync(List<Guid> mentioned, Channel channel, Guid postId, string body, CancellationToken cancellationToken, Guid? authorUserId = null)
	{
		if (mentioned.Count == 0)
			return;
		var authorId = authorUserId ?? (await access.CurrentAsync(cancellationToken)).UserId;
		var author = await AuthorNameAsync(authorId, cancellationToken);
		var channelName = channel.Team?.Name ?? channel.Name;
		await notifier.NotifyAsync(mentioned, new NotificationMessage(WallNotificationKinds.Mention, $"{author} te mencionó en {channelName}",
			SafeMarkdown.ToPlainText(body, 160), WallRoutes.Post(channel.Id, postId)), cancellationToken);
		logger.LogDebug("Mention notifications sent to {Count} users for post {PostId}", mentioned.Count, postId);
	}

	private async Task<string> AuthorNameAsync(Guid userId, CancellationToken cancellationToken) =>
		await db.Set<User>().Where(u => u.Id == userId).Select(u => u.DisplayName).FirstOrDefaultAsync(cancellationToken) ?? "Quorum";

	private async Task<CommentDto> CommentDtoAsync(WallViewer viewer, Channel channel, Guid commentId, CancellationToken cancellationToken)
	{
		var comment = await db.Set<Comment>().AsNoTracking().Include(c => c.AuthorUser).FirstAsync(c => c.Id == commentId, cancellationToken);
		var reactions = await ReactionsAsync(ContentTargetType.Comment, [commentId], viewer.UserId, cancellationToken);
		return ToDto(viewer, channel, comment, reactions.GetValueOrDefault(commentId) ?? [], []);
	}

	private static CommentDto ToDto(WallViewer viewer, Channel channel, Comment c, IReadOnlyList<ReactionSummaryDto> reactions, IReadOnlyList<CommentDto> replies)
	{
		var deleted = c.DeletedAt is not null;
		return new CommentDto(c.Id, c.PostId, c.ParentCommentId, Author(c.AuthorUser), deleted ? string.Empty : c.Body, c.CreatedAt, c.EditedAt, deleted,
			deleted ? [] : reactions, !deleted && c.AuthorUserId == viewer.UserId,
			!deleted && ChannelRules.CanDeleteComment(viewer, channel.Kind, channel.TeamId, c.AuthorUserId), replies);
	}

	private static AuthorDto Author(User user) => new(user.Id, user.DisplayName, user.UserName, ChannelRules.Initials(user.DisplayName));

	private async Task<IReadOnlyList<PostDto>> ToDtosAsync(WallViewer viewer, List<Post> posts, CancellationToken cancellationToken)
	{
		if (posts.Count == 0)
			return [];
		var ids = posts.Select(p => p.Id).ToList();
		var attachments = (await db.Set<PostAttachment>().AsNoTracking().Where(a => ids.Contains(a.PostId))
				.OrderBy(a => a.CreatedAt).ThenBy(a => a.Id)
				.Select(a => new { a.PostId, a.FileId, a.File.Name, a.File.ContentType, a.File.Size })
				.ToListAsync(cancellationToken))
			.ToLookup(a => a.PostId, a => new AttachmentDto(a.FileId, a.Name, a.ContentType, a.Size, AttachmentRules.IsPreviewableImage(a.ContentType)));
		var comments = await db.Set<Comment>().AsNoTracking().Where(c => ids.Contains(c.PostId) && c.DeletedAt == null)
			.GroupBy(c => c.PostId).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, cancellationToken);
		var reactions = await ReactionsAsync(ContentTargetType.Post, ids, viewer.UserId, cancellationToken);
		var questions = (await db.Set<PostQuestion>().AsNoTracking().Where(q => ids.Contains(q.PostId)).OrderBy(q => q.Position).ToListAsync(cancellationToken))
			.ToLookup(q => q.PostId, q => new PostQuestionDto(q.Id, q.Position, q.Text, q.Kind.ToString(), q.Options, q.IsRequired));
		var responseCounts = await db.Set<PostFormResponse>().AsNoTracking().Where(r => ids.Contains(r.PostId))
			.GroupBy(r => r.PostId).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, cancellationToken);
		var mine = (await db.Set<PostFormResponse>().AsNoTracking().Where(r => ids.Contains(r.PostId) && r.UserId == viewer.UserId)
				.Select(r => new { r.PostId, r.CreatedAt, r.EditedAt, Answers = r.Answers.Select(a => new { a.QuestionId, a.Text, a.Options }).ToList() })
				.ToListAsync(cancellationToken))
			.ToDictionary(r => r.PostId, r => new FormResponseDto(r.CreatedAt, r.EditedAt, r.Answers.Select(a => new FormAnswerDto(a.QuestionId, a.Text, a.Options)).ToList()));

		return posts.Select(p =>
		{
			var channel = p.Channel;
			return new PostDto(
				p.Id, p.ChannelId, channel.Team?.Name ?? channel.Name, channel.Kind.ToString(), Author(p.AuthorUser),
				p.Title, p.Body, p.IsPinned, p.IsAnnouncement, p.CreatedAt, p.EditedAt,
				attachments[p.Id].ToList(), reactions.GetValueOrDefault(p.Id) ?? [], comments.GetValueOrDefault(p.Id),
				questions[p.Id].ToList(), mine.GetValueOrDefault(p.Id), responseCounts.GetValueOrDefault(p.Id),
				ChannelRules.CanComment(viewer, channel.Kind, channel.TeamId, channel.IsArchived),
				ChannelRules.CanEdit(viewer, channel.Kind, p.AuthorUserId, channel.IsArchived),
				ChannelRules.CanDelete(viewer, channel.Kind, channel.TeamId, p.AuthorUserId),
				ChannelRules.CanPin(viewer, channel.Kind),
				ChannelRules.CanExport(viewer, channel.Kind));
		}).ToList();
	}

	private async Task<Dictionary<Guid, IReadOnlyList<ReactionSummaryDto>>> ReactionsAsync(ContentTargetType targetType, List<Guid> ids, Guid me, CancellationToken cancellationToken)
	{
		if (ids.Count == 0)
			return new Dictionary<Guid, IReadOnlyList<ReactionSummaryDto>>();
		var rows = await db.Set<Reaction>().AsNoTracking().Where(r => r.TargetType == targetType && ids.Contains(r.TargetId))
			.OrderBy(r => r.CreatedAt).ThenBy(r => r.Id)
			.Select(r => new ReactionRow(r.TargetId, r.Emoji, r.UserId, r.User.DisplayName)).ToListAsync(cancellationToken);
		return ReactionRules.Summarize(rows, me);
	}
}

/// <summary>Pure rules of the feed (unit tested).</summary>
public static class WallFeedRules
{
	/// <summary>Pinned announcements shown on top (HR unpins the old ones so they fall into the history).</summary>
	public const int MaxPinned = 20;

	/// <summary>Start of the recent window: the feed brings by default only what was posted since then.</summary>
	public static DateTimeOffset RecentSince(DateTimeOffset now) => now.AddDays(-WallLimits.RecentDays);
}

/// <summary>A reaction read from the database.</summary>
public sealed record ReactionRow(Guid TargetId, string Emoji, Guid UserId, string UserName);

/// <summary>Pure rules of the reactions (unit tested).</summary>
public static class ReactionRules
{
	/// <summary>An emoji: 1 to 16 UTF-16 chars, none of them ASCII (no letters, digits, spaces or markup).</summary>
	public static bool IsValidEmoji(string? emoji) =>
		!string.IsNullOrEmpty(emoji) && emoji.Length <= 16 && emoji.All(c => c > 127 && !char.IsWhiteSpace(c) && !char.IsControl(c));

	/// <summary>Groups by target and emoji in order of first use.</summary>
	public static Dictionary<Guid, IReadOnlyList<ReactionSummaryDto>> Summarize(IEnumerable<ReactionRow> rows, Guid me) =>
		rows.GroupBy(r => r.TargetId).ToDictionary(
			g => g.Key,
			g => (IReadOnlyList<ReactionSummaryDto>)g.GroupBy(r => r.Emoji)
				.Select(e => new ReactionSummaryDto(e.Key, e.Count(), e.Any(r => r.UserId == me), e.Select(r => r.UserName).ToList()))
				.ToList());
}

/// <summary>Builds the comment threads: roots in order with their replies (one level). Deleted comments only stay if they have live replies.</summary>
public static class CommentTree
{
	public static IReadOnlyList<CommentDto> Build(IReadOnlyList<Comment> comments, Func<Comment, CommentDto> map)
	{
		var replies = comments.Where(c => c.ParentCommentId is not null && c.DeletedAt is null).ToLookup(c => c.ParentCommentId!.Value);
		return comments.Where(c => c.ParentCommentId is null && (c.DeletedAt is null || replies[c.Id].Any()))
			.Select(root => map(root) with { Replies = replies[root.Id].Select(map).ToList() })
			.ToList();
	}
}
