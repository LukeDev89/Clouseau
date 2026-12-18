namespace Quorum.Contracts.Communication;

/// <summary>Channel kinds as text (same names as the model enum).</summary>
public static class ChannelKinds
{
	public const string Announcements = "Announcements";
	public const string Team = "Team";
}

/// <summary>Question kinds of an announcement form (same names as the model enum).</summary>
public static class QuestionKinds
{
	public const string Text = "Text";
	public const string SingleChoice = "SingleChoice";
	public const string MultipleChoice = "MultipleChoice";

	public static readonly IReadOnlyList<string> All = [Text, SingleChoice, MultipleChoice];

	public static bool IsChoice(string? kind) => kind is SingleChoice or MultipleChoice;
}

/// <summary>
/// Channel of the wall: the HR announcements (everybody reads and comments, HR publishes) or a team wall (its members read and comment, the
/// lead publishes). A team channel that was never opened comes with <see cref="Id"/> = Guid.Empty: the web opens it with the team endpoint
/// (get or create).
/// </summary>
public sealed record ChannelDto(
	Guid Id,
	string Kind,
	string Name,
	Guid? TeamId,
	bool IsArchived,
	int UnreadCount,
	DateTimeOffset? LastPostAt,
	bool CanPost,
	bool CanArchive);

public sealed record AuthorDto(Guid UserId, string DisplayName, string UserName, string Initials);

public sealed record AttachmentDto(Guid FileId, string Name, string ContentType, long Size, bool IsImage);

/// <summary>Reactions grouped by emoji: how many, whether the current user is one of them and who (display names).</summary>
public sealed record ReactionSummaryDto(string Emoji, int Count, bool ReactedByMe, IReadOnlyList<string> Users);

/// <summary>Question of an announcement form.</summary>
public sealed record PostQuestionDto(Guid Id, int Position, string Text, string Kind, IReadOnlyList<string> Options, bool IsRequired);

/// <summary>Answer to a question: the text (text questions) or the chosen options (choice questions).</summary>
public sealed record FormAnswerDto(Guid QuestionId, string? Text, IReadOnlyList<string> Options);

/// <summary>Answers of the current user to the form of a post.</summary>
public sealed record FormResponseDto(DateTimeOffset SubmittedAt, DateTimeOffset? EditedAt, IReadOnlyList<FormAnswerDto> Answers);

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
	IReadOnlyList<AttachmentDto> Attachments,
	IReadOnlyList<ReactionSummaryDto> Reactions,
	int CommentCount,
	IReadOnlyList<PostQuestionDto> Questions,
	FormResponseDto? MyResponse,
	int ResponseCount,
	bool CanComment,
	bool CanEdit,
	bool CanDelete,
	bool CanPin,
	bool CanExport);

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

/// <summary>
/// Feed query (the pinned announcements come apart, see the pinned endpoint). Without <see cref="ChannelId"/> it is "everything I can see":
/// the HR announcements and my teams. Newest first; by default only the last <see cref="WallLimits.RecentDays"/> days, with
/// <see cref="IncludeHistory"/> the whole history. <see cref="Skip"/> is how many posts the client already has (incremental "see more").
/// </summary>
public sealed class FeedQuery
{
	public const int DefaultPageSize = 10;
	public const int MaxPageSize = 50;
	public Guid? ChannelId { get; set; }
	public int Skip { get; set; }
	public int PageSize { get; set; } = DefaultPageSize;
	public bool IncludeHistory { get; set; }
}

/// <summary>
/// A page of the feed. <see cref="Total"/> counts the posts of the window (recent or whole history); <see cref="HasOlder"/> says there are
/// posts older than the recent window that were not loaded (the web offers "see previous posts").
/// </summary>
public sealed record FeedPageDto(IReadOnlyList<PostDto> Items, int Total, bool HasOlder);

/// <summary>Question of the form when creating or editing an announcement.</summary>
public sealed class PostQuestionInput
{
	public string Text { get; set; } = string.Empty;
	public string Kind { get; set; } = QuestionKinds.Text;
	public List<string> Options { get; set; } = [];
	public bool IsRequired { get; set; }
}

public sealed class CreatePostRequest
{
	public Guid ChannelId { get; set; }
	public string? Title { get; set; }
	public string Body { get; set; } = string.Empty;
	/// <summary>Pinned on top from the start (only announcements).</summary>
	public bool IsPinned { get; set; }
	public List<Guid> AttachmentFileIds { get; set; } = [];
	/// <summary>Optional form (only announcements).</summary>
	public List<PostQuestionInput> Questions { get; set; } = [];
}

public sealed class UpdatePostRequest
{
	public string? Title { get; set; }
	public string Body { get; set; } = string.Empty;
	/// <summary>New form; null keeps the current one. It cannot change once somebody answered.</summary>
	public List<PostQuestionInput>? Questions { get; set; }
}

public sealed class PinPostRequest
{
	public bool IsPinned { get; set; }
}

public sealed class FormAnswerInput
{
	public Guid QuestionId { get; set; }
	public string? Text { get; set; }
	public List<string> Options { get; set; } = [];
}

/// <summary>Answers of the current user to the form of an announcement (creates or replaces the previous ones).</summary>
public sealed class SubmitFormResponseRequest
{
	public List<FormAnswerInput> Answers { get; set; } = [];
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
	/// <summary>The feed brings by default only the posts of the last days (plus every pinned announcement); older ones on demand.</summary>
	public const int RecentDays = 60;
	public const int MaxQuestions = 20;
	public const int QuestionMaxLength = 500;
	public const int MaxOptions = 20;
	public const int OptionMaxLength = 200;
	public const int AnswerMaxLength = 2_000;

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
	public const string TeamPost = "communication.teamPost";

	/// <summary>Not a notification: a NotificationPreference with this kind and Email = true turns on the daily digest e-mail.</summary>
	public const string DailyDigest = "communication.dailyDigest";

	public static readonly IReadOnlyList<string> All = [Mention, Announcement, TeamPost, Comment, Reply];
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
