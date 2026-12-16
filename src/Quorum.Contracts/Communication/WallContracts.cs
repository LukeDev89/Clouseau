namespace Quorum.Contracts.Communication;

/// <summary>Channel kinds as text (same names as the model enum).</summary>
public static class ChannelKinds
{
	public const string General = "General";
	public const string Announcements = "Announcements";
	public const string Team = "Team";
	public const string Project = "Project";
}

/// <summary>
/// Channel of the wall. A team or project channel that was never opened comes with <see cref="Id"/> = Guid.Empty: the web opens it with
/// the team/project endpoint (get or create).
/// </summary>
public sealed record ChannelDto(
	Guid Id,
	string Kind,
	string Name,
	Guid? TeamId,
	Guid? ProjectId,
	bool IsArchived,
	int UnreadCount,
	DateTimeOffset? LastPostAt,
	bool CanPost,
	bool CanArchive);

public sealed record AuthorDto(Guid UserId, string DisplayName, string UserName, string Initials);

public sealed record AttachmentDto(Guid FileId, string Name, string ContentType, long Size, bool IsImage);

/// <summary>Reactions grouped by emoji: how many, whether the current user is one of them and who (display names).</summary>
public sealed record ReactionSummaryDto(string Emoji, int Count, bool ReactedByMe, IReadOnlyList<string> Users);

/// <summary>Card of a system post (for example a published RAG report): title, subtitle, status and link.</summary>
public sealed record RelatedCardDto(string Type, Guid Id, string Title, string? Subtitle, string? Status, string? Link);

public sealed record PostDto(
	Guid Id,
	Guid ChannelId,
	string ChannelName,
	string ChannelKind,
	AuthorDto Author,
	string? Title,
	string Body,
	bool IsPinned,
	bool IsAnnouncement,
	DateTimeOffset CreatedAt,
	DateTimeOffset? EditedAt,
	RelatedCardDto? Related,
	IReadOnlyList<AttachmentDto> Attachments,
	IReadOnlyList<ReactionSummaryDto> Reactions,
	int CommentCount,
	bool CanEdit,
	bool CanDelete,
	bool CanPin);

public sealed record CommentDto(
	Guid Id,
	Guid PostId,
	Guid? ParentCommentId,
	AuthorDto Author,
	string Body,
	DateTimeOffset CreatedAt,
	DateTimeOffset? EditedAt,
	bool IsDeleted,
	IReadOnlyList<ReactionSummaryDto> Reactions,
	bool CanEdit,
	bool CanDelete,
	IReadOnlyList<CommentDto> Replies);

public sealed record ChannelMemberDto(Guid UserId, string DisplayName, string UserName, string Initials);

/// <summary>Members of a channel (the first ones) and how many there are in total.</summary>
public sealed record ChannelMembersDto(int Total, IReadOnlyList<ChannelMemberDto> Members);

public sealed record MentionCandidateDto(Guid UserId, string UserName, string DisplayName, string Initials);

/// <summary>Feed query. Without <see cref="ChannelId"/> it is "everything I can see".</summary>
public sealed class FeedQuery
{
	public const int DefaultPageSize = 10;
	public Guid? ChannelId { get; set; }
	public int Page { get; set; } = 1;
	public int PageSize { get; set; } = DefaultPageSize;
	public bool AnnouncementsOnly { get; set; }
}

public sealed class CreatePostRequest
{
	public Guid ChannelId { get; set; }
	public string? Title { get; set; }
	public string Body { get; set; } = string.Empty;
	public bool IsAnnouncement { get; set; }
	public List<Guid> AttachmentFileIds { get; set; } = [];
}

public sealed class UpdatePostRequest
{
	public string? Title { get; set; }
	public string Body { get; set; } = string.Empty;
}

public sealed class PinPostRequest
{
	public bool IsPinned { get; set; }
}

public sealed class CreateCommentRequest
{
	public string Body { get; set; } = string.Empty;
	public Guid? ParentCommentId { get; set; }
}

public sealed class UpdateCommentRequest
{
	public string Body { get; set; } = string.Empty;
}

public sealed class ToggleReactionRequest
{
	public string Emoji { get; set; } = string.Empty;
}

/// <summary>Limits shared by the API and the web.</summary>
public static class WallLimits
{
	public const int TitleMaxLength = 200;
	public const int BodyMaxLength = 20_000;
	public const int CommentMaxLength = 5_000;
	public const int MaxAttachmentsPerPost = 10;
	/// <summary>8 MB per file.</summary>
	public const long MaxAttachmentBytes = 8_000_000;

	/// <summary>Quick reactions offered by the web (any short emoji is accepted).</summary>
	public static readonly IReadOnlyList<string> QuickEmojis = ["👍", "❤️", "🎉", "😂", "😮", "🙏", "👀", "✅"];
}

/// <summary>Notification kinds of the wall (column Notification.Kind).</summary>
public static class WallNotificationKinds
{
	public const string Mention = "communication.mention";
	public const string Announcement = "communication.announcement";
	public const string Comment = "communication.comment";
	public const string Reply = "communication.reply";

	/// <summary>Not a notification: a NotificationPreference with this kind and Email = true turns on the daily digest e-mail.</summary>
	public const string DailyDigest = "communication.dailyDigest";

	public static readonly IReadOnlyList<string> All = [Mention, Announcement, Comment, Reply];
}

public sealed record NotificationPreferenceDto(string Kind, bool InApp, bool Email);

public sealed class NotificationPreferencesDto
{
	public List<NotificationPreferenceDto> Items { get; set; } = [];
	public bool DailyDigest { get; set; }
}

/// <summary>Web route of the wall (the link of the notifications).</summary>
public static class WallRoutes
{
	public const string Wall = "/wall";
	public const string Preferences = "/profile/notifications";

	public static string Post(Guid channelId, Guid postId) => $"{Wall}?channel={channelId}&post={postId}";

	public static string Channel(Guid channelId) => $"{Wall}?channel={channelId}";
}
