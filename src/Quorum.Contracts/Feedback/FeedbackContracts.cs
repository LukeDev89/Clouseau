using System.Text.Json.Serialization;
using Quorum.Contracts.Comun;

namespace Quorum.Contracts.Feedback;

[JsonConverter(typeof(JsonStringEnumConverter<FeedbackCycleState>))]
public enum FeedbackCycleState
{
	Draft,
	Open,
	Closed,
}

[JsonConverter(typeof(JsonStringEnumConverter<FeedbackReviewState>))]
public enum FeedbackReviewState
{
	Pending,
	InProgress,
	Shared,
	Acknowledged,
}

/// <summary>Which reviews a list returns: every visible one, the ones about me (shared) or the ones I have to write.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<FeedbackReviewScope>))]
public enum FeedbackReviewScope
{
	Visible,
	AboutMe,
	ToReview,
}

/// <summary>Rating scale (1 to 4).</summary>
public static class FeedbackRatings
{
	public const int Deficiente = 1;
	public const int Regular = 2;
	public const int Bueno = 3;
	public const int Excelente = 4;
	public const int Min = Deficiente;
	public const int Max = Excelente;
}

public sealed record FeedbackCriterionDto(Guid Id, Guid CategoryId, string Name, string? Description, int Order, bool IsActive);

public sealed record FeedbackCategoryDto(Guid Id, string Name, int Order, IReadOnlyList<FeedbackCriterionDto> Criteria);

public sealed class SaveFeedbackCategoryRequest
{
	public string Name { get; set; } = string.Empty;
	public int Order { get; set; }
}

public sealed class SaveFeedbackCriterionRequest
{
	public string Name { get; set; } = string.Empty;
	public string? Description { get; set; }
	public int Order { get; set; }
	public bool IsActive { get; set; } = true;
}

public sealed record FeedbackCycleDto(
	Guid Id,
	string Name,
	DateOnly StartDate,
	DateOnly EndDate,
	FeedbackCycleState State,
	int Reviews,
	int Shared,
	int Acknowledged);

public sealed class FeedbackCycleQuery : PageQuery
{
	public FeedbackCycleState? State { get; set; }
}

public sealed class SaveFeedbackCycleRequest
{
	public string Name { get; set; } = string.Empty;
	public DateOnly StartDate { get; set; }
	public DateOnly EndDate { get; set; }
}

/// <summary>Result of opening a cycle: reviews created and active people left out because they have no manager (reviewer).</summary>
public sealed record OpenFeedbackCycleResult(FeedbackCycleDto Cycle, int Created, IReadOnlyList<LookupItem> PeopleWithoutReviewer);

public sealed class AddFeedbackReviewRequest
{
	public Guid PersonId { get; set; }
	public Guid ReviewerPersonId { get; set; }
}

public sealed class FeedbackReviewQuery : PageQuery
{
	public FeedbackReviewScope Scope { get; set; } = FeedbackReviewScope.Visible;
	public Guid? CycleId { get; set; }
	public FeedbackReviewState? State { get; set; }
	public Guid? PersonId { get; set; }
}

public sealed record FeedbackReviewListItemDto(
	Guid Id,
	Guid CycleId,
	string CycleName,
	FeedbackCycleState CycleState,
	Guid PersonId,
	string PersonName,
	Guid ReviewerPersonId,
	string ReviewerName,
	FeedbackReviewState State,
	decimal? Average,
	DateTimeOffset? SharedAt,
	DateTimeOffset? AcknowledgedAt);

public sealed record FeedbackScoreDto(Guid CriterionId, string Name, string? Description, int? Rating, string? Comment);

public sealed record FeedbackReviewCategoryDto(Guid CategoryId, string Name, decimal? Average, IReadOnlyList<FeedbackScoreDto> Criteria);

public sealed record FeedbackCommentDto(Guid Id, Guid AuthorUserId, string AuthorName, string Body, DateTimeOffset CreatedAt, bool IsMine);

/// <summary>What the current user can do with a review (the server enforces it again on every action).</summary>
public sealed record FeedbackReviewPermissions(bool Edit, bool Share, bool Acknowledge, bool Comment, bool Reassign);

public sealed record FeedbackReviewDto(
	Guid Id,
	Guid CycleId,
	string CycleName,
	FeedbackCycleState CycleState,
	DateOnly CycleStartDate,
	DateOnly CycleEndDate,
	Guid PersonId,
	string PersonName,
	Guid ReviewerPersonId,
	string ReviewerName,
	FeedbackReviewState State,
	string? Strengths,
	string? Improvements,
	string? Goals,
	decimal? Average,
	DateTimeOffset? SharedAt,
	DateTimeOffset? AcknowledgedAt,
	IReadOnlyList<FeedbackReviewCategoryDto> Categories,
	IReadOnlyList<FeedbackCommentDto> Comments,
	FeedbackReviewPermissions Can);

public sealed class SaveFeedbackScore
{
	public Guid CriterionId { get; set; }
	public int? Rating { get; set; }
	public string? Comment { get; set; }
}

public sealed class SaveFeedbackReviewRequest
{
	public List<SaveFeedbackScore> Scores { get; set; } = [];
	public string? Strengths { get; set; }
	public string? Improvements { get; set; }
	public string? Goals { get; set; }
}

public sealed class AddFeedbackCommentRequest
{
	public string Body { get; set; } = string.Empty;
}

public sealed class ReassignFeedbackReviewRequest
{
	public Guid ReviewerPersonId { get; set; }
}

public sealed record FeedbackCategoryAverageDto(Guid CategoryId, string Name, decimal? Average);

public sealed record FeedbackHistoryItemDto(
	Guid ReviewId,
	Guid CycleId,
	string CycleName,
	DateOnly StartDate,
	DateOnly EndDate,
	FeedbackReviewState State,
	string ReviewerName,
	decimal? Average,
	IReadOnlyList<FeedbackCategoryAverageDto> Categories);

/// <summary>Reviews of a person (oldest first) with the average per category: the evolution across cycles.</summary>
public sealed record FeedbackHistoryDto(Guid PersonId, string PersonName, IReadOnlyList<FeedbackHistoryItemDto> Items);

public sealed record FeedbackSummaryDto(int PendingToReview, int SharedToAcknowledge, FeedbackCycleDto? CurrentCycle);
