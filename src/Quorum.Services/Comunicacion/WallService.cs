using System.Globalization;
using Microsoft.Extensions.Logging;
using Quorum.Contracts.Comun;
using Quorum.Contracts.Comunicacion;
using Quorum.Contracts.Errores;
using Quorum.Contracts.Seguridad;
using Quorum.Model.Comunicacion;
using Quorum.Model.Reportes;
using Quorum.Model.Seguridad;
using Quorum.Model.Sistema;
using Quorum.Services.Comunicacion.Realtime;
using Quorum.Services.Notificaciones;
using Quorum.Services.Seguridad;

namespace Quorum.Services.Comunicacion;

/// <summary>Posts, comments and reactions of the wall, with the visibility of the channels and the notifications they generate.</summary>
public interface IWallService
{
	Task<PagedResult<PostDto>> FeedAsync(FeedQuery query, CancellationToken cancellationToken = default);
	Task<IReadOnlyList<PostDto>> PinnedAsync(Guid? channelId, CancellationToken cancellationToken = default);
	Task<PostDto> GetPostAsync(Guid postId, CancellationToken cancellationToken = default);
	Task<PostDto> CreatePostAsync(CreatePostRequest request, CancellationToken cancellationToken = default);
	Task<PostDto> UpdatePostAsync(Guid postId, UpdatePostRequest request, CancellationToken cancellationToken = default);
	Task DeletePostAsync(Guid postId, CancellationToken cancellationToken = default);
	Task<PostDto> PinPostAsync(Guid postId, bool pinned, CancellationToken cancellationToken = default);
	Task<IReadOnlyList<ReactionSummaryDto>> ToggleReactionAsync(ContentTargetType targetType, Guid targetId, string emoji, CancellationToken cancellationToken = default);
	Task<IReadOnlyList<CommentDto>> CommentsAsync(Guid postId, CancellationToken cancellationToken = default);
	Task<CommentDto> CreateCommentAsync(Guid postId, CreateCommentRequest request, CancellationToken cancellationToken = default);
	Task<CommentDto> UpdateCommentAsync(Guid commentId, UpdateCommentRequest request, CancellationToken cancellationToken = default);
	Task DeleteCommentAsync(Guid commentId, CancellationToken cancellationToken = default);

	/// <summary>Post made by another module (no permission checks: the caller decided). Creates the team/project channel if missing.</summary>
	Task<Guid> CreateSystemPostAsync(ChannelKind kind, Guid? teamId, Guid? projectId, Guid authorUserId, string body, string? relatedType, Guid? relatedId, CancellationToken cancellationToken = default);
}

public sealed class WallService(
	QuorumDbContext db,
	IWallAccess access,
	IChannelService channels,
	INotifier notifier,
	IWallRealtime realtime,
	IAuditLogger audit,
	TimeProvider clock,
	ILogger<WallService> logger) : IWallService
{
	/// <summary>Related type of the RAG report posts (module Reportes).</summary>
	public const string RagReportType = "RagReport";

	public async Task<PagedResult<PostDto>> FeedAsync(FeedQuery query, CancellationToken cancellationToken = default)
	{
		var viewer = await access.CurrentAsync(cancellationToken);
		var posts = db.Set<Post>().AsNoTracking().Where(p => p.DeletedAt == null);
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
		if (query.AnnouncementsOnly)
			posts = posts.Where(p => p.IsAnnouncement);

		var page = Math.Max(1, query.Page);
		var size = Math.Clamp(query.PageSize, 1, 50);
		var total = await posts.CountAsync(cancellationToken);
		var items = await WithChannel(posts).OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id)
			.Skip((page - 1) * size).Take(size).ToListAsync(cancellationToken);
		return new PagedResult<PostDto>(await ToDtosAsync(viewer, items, cancellationToken), total, page, size);
	}

	public async Task<IReadOnlyList<PostDto>> PinnedAsync(Guid? channelId, CancellationToken cancellationToken = default)
	{
		var viewer = await access.CurrentAsync(cancellationToken);
		var posts = db.Set<Post>().AsNoTracking().Where(p => p.DeletedAt == null && p.IsPinned);
		if (channelId is { } id)
		{
			await access.VisibleChannelAsync(viewer, id, cancellationToken);
			posts = posts.Where(p => p.ChannelId == id);
		}
		else
		{
			var visible = access.VisibleChannels(viewer).Where(c => !c.IsArchived).Select(c => c.Id);
			posts = posts.Where(p => visible.Contains(p.ChannelId));
		}
		var items = await WithChannel(posts).OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id).Take(10).ToListAsync(cancellationToken);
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
		if (channel.Kind == ChannelKind.Announcements && !viewer.CanAnnounce || request.IsAnnouncement && !viewer.CanAnnounce)
			throw new ForbiddenException("Para publicar anuncios necesitás el permiso Muro.Anunciar.", ErrorCodes.Wall.AnnouncementNotAllowed);
		if (!ChannelRules.CanPost(viewer, channel.Kind, channel.IsArchived))
			throw new ForbiddenException();

		var fileIds = request.AttachmentFileIds.Distinct().ToList();
		if (fileIds.Count > 0)
		{
			var usable = await db.Set<StoredFile>().Where(f => fileIds.Contains(f.Id) && f.CreatedBy == viewer.UserId)
				.Where(f => !db.Set<PostAttachment>().Any(a => a.FileId == f.Id)).CountAsync(cancellationToken);
			if (usable != fileIds.Count)
				throw new ValidationRuleException("Algún adjunto no existe o ya se usó.", ErrorCodes.Wall.AttachmentNotFound);
		}

		var post = new Post
		{
			ChannelId = channel.Id,
			AuthorUserId = viewer.UserId,
			Title = Clean(request.Title),
			Body = request.Body.Trim(),
			IsAnnouncement = request.IsAnnouncement || channel.Kind == ChannelKind.Announcements,
		};
		foreach (var fileId in fileIds)
			post.Attachments.Add(new PostAttachment { FileId = fileId });
		db.Add(post);
		await db.SaveChangesAsync(cancellationToken);
		await AfterPostCreatedAsync(channel, post, cancellationToken);
		return await GetPostAsync(post.Id, cancellationToken);
	}

	public async Task<Guid> CreateSystemPostAsync(ChannelKind kind, Guid? teamId, Guid? projectId, Guid authorUserId, string body, string? relatedType, Guid? relatedId, CancellationToken cancellationToken = default)
	{
		var channel = await channels.ResolveForSystemAsync(kind, teamId, projectId, cancellationToken);
		var post = new Post
		{
			ChannelId = channel.Id,
			AuthorUserId = authorUserId,
			Body = string.IsNullOrWhiteSpace(body) ? "-" : body.Trim(),
			IsAnnouncement = kind == ChannelKind.Announcements,
			RelatedType = Clean(relatedType) is { } type ? type[..Math.Min(type.Length, 50)] : null,
			RelatedId = relatedId,
		};
		db.Add(post);
		await db.SaveChangesAsync(cancellationToken);
		await AfterPostCreatedAsync(channel, post, cancellationToken);
		return post.Id;
	}

	public async Task<PostDto> UpdatePostAsync(Guid postId, UpdatePostRequest request, CancellationToken cancellationToken = default)
	{
		var viewer = await access.CurrentAsync(cancellationToken);
		var post = await VisiblePostAsync(viewer, postId, cancellationToken, tracking: true);
		EnsureOpen(post.Channel);
		if (post.AuthorUserId != viewer.UserId)
			throw new ForbiddenException("Solo el autor puede editar la publicación.", ErrorCodes.Wall.NotAuthor);
		post.Title = Clean(request.Title);
		post.Body = request.Body.Trim();
		post.EditedAt = clock.GetUtcNow();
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
		var own = post.AuthorUserId == viewer.UserId;
		if (!own && !viewer.CanModerate)
			throw new ForbiddenException("Solo el autor o un moderador pueden borrar la publicación.", ErrorCodes.Wall.NotAuthor);
		post.DeletedAt = clock.GetUtcNow();
		post.IsPinned = false;
		await db.SaveChangesAsync(cancellationToken);
		if (!own)
			await audit.LogAsync(WallAuditActions.PostDeletedByModerator, nameof(Post), post.Id.ToString(), new { post.ChannelId, post.AuthorUserId }, cancellationToken);
		await realtime.PublishAsync(RealtimeHub.PostDeleted, new WallEvent(post.ChannelId, post.Id), announceActivity: true);
	}

	public async Task<PostDto> PinPostAsync(Guid postId, bool pinned, CancellationToken cancellationToken = default)
	{
		var viewer = await access.CurrentAsync(cancellationToken);
		if (!viewer.CanPin)
			throw new ForbiddenException();
		var post = await VisiblePostAsync(viewer, postId, cancellationToken, tracking: true);
		if (post.IsPinned != pinned)
		{
			post.IsPinned = pinned;
			await db.SaveChangesAsync(cancellationToken);
			await realtime.PublishAsync(RealtimeHub.PostChanged, new WallEvent(post.ChannelId, post.Id));
		}
		return await GetPostAsync(post.Id, cancellationToken);
	}

	public async Task<IReadOnlyList<ReactionSummaryDto>> ToggleReactionAsync(ContentTargetType targetType, Guid targetId, string emoji, CancellationToken cancellationToken = default)
	{
		var viewer = await access.CurrentAsync(cancellationToken);
		emoji = emoji.Trim();
		if (!ReactionRules.IsValidEmoji(emoji))
			throw new ValidationRuleException("La reacción tiene que ser un emoji.", ErrorCodes.Wall.InvalidEmoji);
		Guid channelId;
		Guid postId;
		if (targetType == ContentTargetType.Post)
		{
			var post = await VisiblePostAsync(viewer, targetId, cancellationToken);
			EnsureOpen(post.Channel);
			(channelId, postId) = (post.ChannelId, post.Id);
		}
		else
		{
			var comment = await VisibleCommentAsync(viewer, targetId, cancellationToken);
			EnsureOpen(comment.Post.Channel);
			(channelId, postId) = (comment.Post.ChannelId, comment.PostId);
		}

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
		await realtime.PublishAsync(RealtimeHub.ReactionsChanged, new WallEvent(channelId, postId, targetType == ContentTargetType.Comment ? targetId : null));
		return (await ReactionsAsync(targetType, [targetId], viewer.UserId, cancellationToken)).GetValueOrDefault(targetId) ?? [];
	}

	public async Task<IReadOnlyList<CommentDto>> CommentsAsync(Guid postId, CancellationToken cancellationToken = default)
	{
		var viewer = await access.CurrentAsync(cancellationToken);
		await VisiblePostAsync(viewer, postId, cancellationToken);
		var rows = await db.Set<Comment>().AsNoTracking().Include(c => c.AuthorUser).Where(c => c.PostId == postId)
			.OrderBy(c => c.CreatedAt).ThenBy(c => c.Id).ToListAsync(cancellationToken);
		var reactions = await ReactionsAsync(ContentTargetType.Comment, rows.Select(c => c.Id).ToList(), viewer.UserId, cancellationToken);
		return CommentTree.Build(rows, c => ToDto(viewer, c, reactions.GetValueOrDefault(c.Id) ?? [], []));
	}

	public async Task<CommentDto> CreateCommentAsync(Guid postId, CreateCommentRequest request, CancellationToken cancellationToken = default)
	{
		var viewer = await access.CurrentAsync(cancellationToken);
		var post = await VisiblePostAsync(viewer, postId, cancellationToken);
		EnsureOpen(post.Channel);
		if (!viewer.Has(QuorumPermissions.Muro.Publicar))
			throw new ForbiddenException();

		Comment? parent = null;
		if (request.ParentCommentId is { } parentId)
		{
			parent = await db.Set<Comment>().AsNoTracking().FirstOrDefaultAsync(c => c.Id == parentId && c.PostId == post.Id && c.DeletedAt == null, cancellationToken)
				?? throw new ValidationRuleException("El comentario al que respondés no existe.", ErrorCodes.Wall.InvalidParentComment);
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
		return await CommentDtoAsync(viewer, comment.Id, cancellationToken);
	}

	public async Task<CommentDto> UpdateCommentAsync(Guid commentId, UpdateCommentRequest request, CancellationToken cancellationToken = default)
	{
		var viewer = await access.CurrentAsync(cancellationToken);
		var comment = await VisibleCommentAsync(viewer, commentId, cancellationToken, tracking: true);
		EnsureOpen(comment.Post.Channel);
		if (comment.AuthorUserId != viewer.UserId)
			throw new ForbiddenException("Solo el autor puede editar el comentario.", ErrorCodes.Wall.NotAuthor);
		comment.Body = request.Body.Trim();
		comment.EditedAt = clock.GetUtcNow();
		await db.SaveChangesAsync(cancellationToken);
		var mentioned = await SaveMentionsAsync(comment.Post.Channel, comment.Body, viewer.UserId, ContentTargetType.Comment, comment.Id, cancellationToken);
		await NotifyMentionsAsync(mentioned, comment.Post.Channel, comment.PostId, comment.Body, cancellationToken);
		await realtime.PublishAsync(RealtimeHub.CommentsChanged, new WallEvent(comment.Post.ChannelId, comment.PostId, comment.Id));
		return await CommentDtoAsync(viewer, comment.Id, cancellationToken);
	}

	public async Task DeleteCommentAsync(Guid commentId, CancellationToken cancellationToken = default)
	{
		var viewer = await access.CurrentAsync(cancellationToken);
		var comment = await VisibleCommentAsync(viewer, commentId, cancellationToken, tracking: true);
		var own = comment.AuthorUserId == viewer.UserId;
		if (!own && !viewer.CanModerate)
			throw new ForbiddenException("Solo el autor o un moderador pueden borrar el comentario.", ErrorCodes.Wall.NotAuthor);
		comment.DeletedAt = clock.GetUtcNow();
		await db.SaveChangesAsync(cancellationToken);
		if (!own)
			await audit.LogAsync(WallAuditActions.CommentDeletedByModerator, nameof(Comment), comment.Id.ToString(), new { comment.PostId, comment.AuthorUserId }, cancellationToken);
		await realtime.PublishAsync(RealtimeHub.CommentsChanged, new WallEvent(comment.Post.ChannelId, comment.PostId, comment.Id));
	}

	// ---------------------------------------------------------------- internals

	private static IQueryable<Post> WithChannel(IQueryable<Post> posts) =>
		posts.Include(p => p.AuthorUser).Include(p => p.Channel).ThenInclude(c => c.Team).Include(p => p.Channel).ThenInclude(c => c.Project);

	private static void EnsureOpen(Channel channel)
	{
		if (channel.IsArchived)
			throw new QuorumException(ErrorCodes.Wall.ChannelArchived, "El canal está archivado: no admite publicaciones nuevas.");
	}

	private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

	private async Task<Post> VisiblePostAsync(WallViewer viewer, Guid postId, CancellationToken cancellationToken, bool tracking = false)
	{
		var query = WithChannel(db.Set<Post>());
		if (!tracking)
			query = query.AsNoTracking();
		var post = await query.FirstOrDefaultAsync(p => p.Id == postId && p.DeletedAt == null, cancellationToken)
			?? throw new NotFoundException("La publicación no existe o fue borrada.");
		if (!ChannelRules.CanSee(viewer, post.Channel.Kind, post.Channel.TeamId, post.Channel.ProjectId))
			throw new ForbiddenException("No participás de este canal.", ErrorCodes.Wall.ChannelNotVisible);
		return post;
	}

	private async Task<Comment> VisibleCommentAsync(WallViewer viewer, Guid commentId, CancellationToken cancellationToken, bool tracking = false)
	{
		var query = db.Set<Comment>().Include(c => c.AuthorUser).Include(c => c.Post).ThenInclude(p => p.Channel).AsQueryable();
		if (!tracking)
			query = query.AsNoTracking();
		var comment = await query.FirstOrDefaultAsync(c => c.Id == commentId && c.DeletedAt == null && c.Post.DeletedAt == null, cancellationToken)
			?? throw new NotFoundException("El comentario no existe o fue borrado.");
		var channel = comment.Post.Channel;
		if (!ChannelRules.CanSee(viewer, channel.Kind, channel.TeamId, channel.ProjectId))
			throw new ForbiddenException("No participás de este canal.", ErrorCodes.Wall.ChannelNotVisible);
		return comment;
	}

	private async Task AfterPostCreatedAsync(Channel channel, Post post, CancellationToken cancellationToken)
	{
		var mentioned = await SaveMentionsAsync(channel, post.Body, post.AuthorUserId, ContentTargetType.Post, post.Id, cancellationToken);
		await NotifyMentionsAsync(mentioned, channel, post.Id, post.Body, cancellationToken, post.AuthorUserId);
		if (post.IsAnnouncement)
		{
			var audience = await access.Audience(channel).Where(u => u.Id != post.AuthorUserId).Select(u => u.Id).ToListAsync(cancellationToken);
			var recipients = audience.Except(mentioned).ToList();
			var author = await AuthorNameAsync(post.AuthorUserId, cancellationToken);
			var title = post.Title ?? SafeMarkdown.ToPlainText(post.Body, 80);
			await notifier.NotifyAsync(recipients, new NotificationMessage(WallNotificationKinds.Announcement, $"Nuevo anuncio: {title}",
				$"{author}: {SafeMarkdown.ToPlainText(post.Body, 160)}", WallRoutes.Post(channel.Id, post.Id)), cancellationToken);
		}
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
			if (viewer is null || !ChannelRules.CanSee(viewer, channel.Kind, channel.TeamId, channel.ProjectId))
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
		var channelName = channel.Team?.Name ?? channel.Project?.Name ?? channel.Name;
		await notifier.NotifyAsync(mentioned, new NotificationMessage(WallNotificationKinds.Mention, $"{author} te mencionó en {channelName}",
			SafeMarkdown.ToPlainText(body, 160), WallRoutes.Post(channel.Id, postId)), cancellationToken);
		logger.LogDebug("Mention notifications sent to {Count} users for post {PostId}", mentioned.Count, postId);
	}

	private async Task<string> AuthorNameAsync(Guid userId, CancellationToken cancellationToken) =>
		await db.Set<User>().Where(u => u.Id == userId).Select(u => u.DisplayName).FirstOrDefaultAsync(cancellationToken) ?? "Quorum";

	private async Task<CommentDto> CommentDtoAsync(WallViewer viewer, Guid commentId, CancellationToken cancellationToken)
	{
		var comment = await db.Set<Comment>().AsNoTracking().Include(c => c.AuthorUser).FirstAsync(c => c.Id == commentId, cancellationToken);
		var reactions = await ReactionsAsync(ContentTargetType.Comment, [commentId], viewer.UserId, cancellationToken);
		return ToDto(viewer, comment, reactions.GetValueOrDefault(commentId) ?? [], []);
	}

	private static CommentDto ToDto(WallViewer viewer, Comment c, IReadOnlyList<ReactionSummaryDto> reactions, IReadOnlyList<CommentDto> replies)
	{
		var deleted = c.DeletedAt is not null;
		return new CommentDto(c.Id, c.PostId, c.ParentCommentId, Author(c.AuthorUser), deleted ? string.Empty : c.Body, c.CreatedAt, c.EditedAt, deleted,
			deleted ? [] : reactions, !deleted && c.AuthorUserId == viewer.UserId, !deleted && (c.AuthorUserId == viewer.UserId || viewer.CanModerate), replies);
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
		var related = await RelatedCardsAsync(posts, cancellationToken);

		return posts.Select(p => new PostDto(
			p.Id, p.ChannelId, p.Channel.Team?.Name ?? p.Channel.Project?.Name ?? p.Channel.Name, p.Channel.Kind.ToString(), Author(p.AuthorUser),
			p.Title, p.Body, p.IsPinned, p.IsAnnouncement, p.CreatedAt, p.EditedAt,
			p.RelatedType is { } type && p.RelatedId is { } relatedId ? related.GetValueOrDefault(p.Id) ?? new RelatedCardDto(type, relatedId, type, null, null, null) : null,
			attachments[p.Id].ToList(), reactions.GetValueOrDefault(p.Id) ?? [], comments.GetValueOrDefault(p.Id),
			p.AuthorUserId == viewer.UserId && !p.Channel.IsArchived,
			p.AuthorUserId == viewer.UserId || viewer.CanModerate,
			viewer.CanPin)).ToList();
	}

	/// <summary>Cards of the system posts. Known today: RAG reports (link to the report).</summary>
	private async Task<Dictionary<Guid, RelatedCardDto>> RelatedCardsAsync(List<Post> posts, CancellationToken cancellationToken)
	{
		var cards = new Dictionary<Guid, RelatedCardDto>();
		var rag = posts.Where(p => p.RelatedType == RagReportType && p.RelatedId is not null).ToList();
		if (rag.Count > 0)
		{
			var ids = rag.Select(p => p.RelatedId!.Value).ToList();
			var reports = await db.Set<RagReport>().AsNoTracking().Where(r => ids.Contains(r.Id))
				.Select(r => new { r.Id, ProjectName = r.Project.Name, r.WeekStart, r.OverallStatus }).ToDictionaryAsync(r => r.Id, cancellationToken);
			foreach (var post in rag)
			{
				var id = post.RelatedId!.Value;
				cards[post.Id] = reports.TryGetValue(id, out var r)
					? new RelatedCardDto(RagReportType, id, r.ProjectName, r.WeekStart.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), r.OverallStatus.ToString(), $"/reportes/rag/{id}")
					: new RelatedCardDto(RagReportType, id, RagReportType, null, null, null);
			}
		}
		return cards;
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
