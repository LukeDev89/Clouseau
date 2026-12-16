using Quorum.Contracts.Common;
using Refit;

namespace Quorum.Contracts.Feedback;

/// <summary>
/// Feedback module API (routes under /api/feedback): criteria catalog, cycles, reviews with their comment thread and per person history.
/// </summary>
[QuorumApi]
public interface IFeedbackApi
{
	[Get("/api/feedback/summary")]
	Task<FeedbackSummaryDto> SummaryAsync(CancellationToken cancellationToken = default);

	// Catalog
	[Get("/api/feedback/categories")]
	Task<IReadOnlyList<FeedbackCategoryDto>> CategoriesAsync([Query] bool includeInactive = false, CancellationToken cancellationToken = default);

	[Post("/api/feedback/categories")]
	Task<FeedbackCategoryDto> CreateCategoryAsync([Body] SaveFeedbackCategoryRequest request, CancellationToken cancellationToken = default);

	[Put("/api/feedback/categories/{id}")]
	Task<FeedbackCategoryDto> UpdateCategoryAsync(Guid id, [Body] SaveFeedbackCategoryRequest request, CancellationToken cancellationToken = default);

	[Delete("/api/feedback/categories/{id}")]
	Task DeleteCategoryAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/feedback/categories/defaults")]
	Task<IReadOnlyList<FeedbackCategoryDto>> LoadDefaultCatalogAsync(CancellationToken cancellationToken = default);

	[Post("/api/feedback/categories/{categoryId}/criteria")]
	Task<FeedbackCriterionDto> CreateCriterionAsync(Guid categoryId, [Body] SaveFeedbackCriterionRequest request, CancellationToken cancellationToken = default);

	[Put("/api/feedback/criteria/{id}")]
	Task<FeedbackCriterionDto> UpdateCriterionAsync(Guid id, [Body] SaveFeedbackCriterionRequest request, CancellationToken cancellationToken = default);

	[Delete("/api/feedback/criteria/{id}")]
	Task DeleteCriterionAsync(Guid id, CancellationToken cancellationToken = default);

	// Cycles
	[Get("/api/feedback/cycles")]
	Task<PagedResult<FeedbackCycleDto>> CyclesAsync([Query] FeedbackCycleQuery query, CancellationToken cancellationToken = default);

	[Get("/api/feedback/cycles/{id}")]
	Task<FeedbackCycleDto> CycleAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/feedback/cycles")]
	Task<FeedbackCycleDto> CreateCycleAsync([Body] SaveFeedbackCycleRequest request, CancellationToken cancellationToken = default);

	[Put("/api/feedback/cycles/{id}")]
	Task<FeedbackCycleDto> UpdateCycleAsync(Guid id, [Body] SaveFeedbackCycleRequest request, CancellationToken cancellationToken = default);

	[Delete("/api/feedback/cycles/{id}")]
	Task DeleteCycleAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/feedback/cycles/{id}/open")]
	Task<OpenFeedbackCycleResult> OpenCycleAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/feedback/cycles/{id}/close")]
	Task<FeedbackCycleDto> CloseCycleAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/feedback/cycles/{id}/reopen")]
	Task<FeedbackCycleDto> ReopenCycleAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/feedback/cycles/{id}/reviews")]
	Task<FeedbackReviewListItemDto> AddReviewAsync(Guid id, [Body] AddFeedbackReviewRequest request, CancellationToken cancellationToken = default);

	// Reviews
	[Get("/api/feedback/reviews")]
	Task<PagedResult<FeedbackReviewListItemDto>> ReviewsAsync([Query] FeedbackReviewQuery query, CancellationToken cancellationToken = default);

	[Get("/api/feedback/reviews/{id}")]
	Task<FeedbackReviewDto> ReviewAsync(Guid id, CancellationToken cancellationToken = default);

	[Put("/api/feedback/reviews/{id}")]
	Task<FeedbackReviewDto> SaveReviewAsync(Guid id, [Body] SaveFeedbackReviewRequest request, CancellationToken cancellationToken = default);

	[Post("/api/feedback/reviews/{id}/share")]
	Task<FeedbackReviewDto> ShareReviewAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/feedback/reviews/{id}/acknowledge")]
	Task<FeedbackReviewDto> AcknowledgeReviewAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/feedback/reviews/{id}/comments")]
	Task<FeedbackCommentDto> AddCommentAsync(Guid id, [Body] AddFeedbackCommentRequest request, CancellationToken cancellationToken = default);

	[Put("/api/feedback/reviews/{id}/reviewer")]
	Task<FeedbackReviewDto> ReassignReviewAsync(Guid id, [Body] ReassignFeedbackReviewRequest request, CancellationToken cancellationToken = default);

	[Delete("/api/feedback/reviews/{id}")]
	Task DeleteReviewAsync(Guid id, CancellationToken cancellationToken = default);

	[Get("/api/feedback/people/{personId}/history")]
	Task<FeedbackHistoryDto> HistoryAsync(Guid personId, CancellationToken cancellationToken = default);
}
