using Microsoft.AspNetCore.Authorization;
using Quorum.Contracts.Comun;
using Quorum.Contracts.Feedback;
using Quorum.Services.Feedback;

namespace Quorum.Api.Controllers.Feedback;

/// <summary>
/// Feedback (routes under /api/feedback). Reading needs any feedback permission; the visibility of each review (reviewer, person evaluated,
/// manager, HR) is applied by the services.
/// </summary>
[Route("api/feedback")]
[Authorize]
[HasAnyPermission(QuorumPermissions.Feedback.Propio, QuorumPermissions.Feedback.Evaluar, QuorumPermissions.Feedback.Configurar)]
public sealed class FeedbackController(IFeedbackCatalogService catalog, IFeedbackCycleService cycles, IFeedbackReviewService reviews) : QuorumControllerBase
{
	[HttpGet("summary")]
	public async Task<ActionResult<FeedbackSummaryDto>> Summary(CancellationToken cancellationToken) => Ok(await reviews.SummaryAsync(cancellationToken));

	// ---- Catalog ----

	[HttpGet("categories")]
	public async Task<ActionResult<IReadOnlyList<FeedbackCategoryDto>>> Categories([FromQuery] bool includeInactive, CancellationToken cancellationToken) =>
		Ok(await catalog.ListAsync(includeInactive, cancellationToken));

	[HttpPost("categories")]
	[HasPermission(QuorumPermissions.Feedback.Configurar)]
	public async Task<ActionResult<FeedbackCategoryDto>> CreateCategory([FromBody] SaveFeedbackCategoryRequest request, CancellationToken cancellationToken) =>
		Ok(await catalog.CreateCategoryAsync(request, cancellationToken));

	[HttpPost("categories/defaults")]
	[HasPermission(QuorumPermissions.Feedback.Configurar)]
	public async Task<ActionResult<IReadOnlyList<FeedbackCategoryDto>>> LoadDefaults(CancellationToken cancellationToken) =>
		Ok(await catalog.LoadDefaultsAsync(cancellationToken));

	[HttpPut("categories/{id:guid}")]
	[HasPermission(QuorumPermissions.Feedback.Configurar)]
	public async Task<ActionResult<FeedbackCategoryDto>> UpdateCategory(Guid id, [FromBody] SaveFeedbackCategoryRequest request, CancellationToken cancellationToken) =>
		Ok(await catalog.UpdateCategoryAsync(id, request, cancellationToken));

	[HttpDelete("categories/{id:guid}")]
	[HasPermission(QuorumPermissions.Feedback.Configurar)]
	public async Task<IActionResult> DeleteCategory(Guid id, CancellationToken cancellationToken)
	{
		await catalog.DeleteCategoryAsync(id, cancellationToken);
		return NoContent();
	}

	[HttpPost("categories/{categoryId:guid}/criteria")]
	[HasPermission(QuorumPermissions.Feedback.Configurar)]
	public async Task<ActionResult<FeedbackCriterionDto>> CreateCriterion(Guid categoryId, [FromBody] SaveFeedbackCriterionRequest request, CancellationToken cancellationToken) =>
		Ok(await catalog.CreateCriterionAsync(categoryId, request, cancellationToken));

	[HttpPut("criteria/{id:guid}")]
	[HasPermission(QuorumPermissions.Feedback.Configurar)]
	public async Task<ActionResult<FeedbackCriterionDto>> UpdateCriterion(Guid id, [FromBody] SaveFeedbackCriterionRequest request, CancellationToken cancellationToken) =>
		Ok(await catalog.UpdateCriterionAsync(id, request, cancellationToken));

	[HttpDelete("criteria/{id:guid}")]
	[HasPermission(QuorumPermissions.Feedback.Configurar)]
	public async Task<IActionResult> DeleteCriterion(Guid id, CancellationToken cancellationToken)
	{
		await catalog.DeleteCriterionAsync(id, cancellationToken);
		return NoContent();
	}

	// ---- Cycles ----

	[HttpGet("cycles")]
	public async Task<ActionResult<PagedResult<FeedbackCycleDto>>> Cycles([FromQuery] FeedbackCycleQuery query, CancellationToken cancellationToken) =>
		Ok(await cycles.ListAsync(query, cancellationToken));

	[HttpGet("cycles/{id:guid}")]
	public async Task<ActionResult<FeedbackCycleDto>> Cycle(Guid id, CancellationToken cancellationToken) => Ok(await cycles.GetAsync(id, cancellationToken));

	[HttpPost("cycles")]
	[HasPermission(QuorumPermissions.Feedback.Configurar)]
	public async Task<ActionResult<FeedbackCycleDto>> CreateCycle([FromBody] SaveFeedbackCycleRequest request, CancellationToken cancellationToken) =>
		Ok(await cycles.CreateAsync(request, cancellationToken));

	[HttpPut("cycles/{id:guid}")]
	[HasPermission(QuorumPermissions.Feedback.Configurar)]
	public async Task<ActionResult<FeedbackCycleDto>> UpdateCycle(Guid id, [FromBody] SaveFeedbackCycleRequest request, CancellationToken cancellationToken) =>
		Ok(await cycles.UpdateAsync(id, request, cancellationToken));

	[HttpDelete("cycles/{id:guid}")]
	[HasPermission(QuorumPermissions.Feedback.Configurar)]
	public async Task<IActionResult> DeleteCycle(Guid id, CancellationToken cancellationToken)
	{
		await cycles.DeleteAsync(id, cancellationToken);
		return NoContent();
	}

	[HttpPost("cycles/{id:guid}/open")]
	[HasPermission(QuorumPermissions.Feedback.Configurar)]
	public async Task<ActionResult<OpenFeedbackCycleResult>> OpenCycle(Guid id, CancellationToken cancellationToken) => Ok(await cycles.OpenAsync(id, cancellationToken));

	[HttpPost("cycles/{id:guid}/close")]
	[HasPermission(QuorumPermissions.Feedback.Configurar)]
	public async Task<ActionResult<FeedbackCycleDto>> CloseCycle(Guid id, CancellationToken cancellationToken) => Ok(await cycles.CloseAsync(id, cancellationToken));

	[HttpPost("cycles/{id:guid}/reopen")]
	[HasPermission(QuorumPermissions.Feedback.Configurar)]
	public async Task<ActionResult<FeedbackCycleDto>> ReopenCycle(Guid id, CancellationToken cancellationToken) => Ok(await cycles.ReopenAsync(id, cancellationToken));

	[HttpPost("cycles/{id:guid}/reviews")]
	[HasPermission(QuorumPermissions.Feedback.Configurar)]
	public async Task<ActionResult<FeedbackReviewListItemDto>> AddReview(Guid id, [FromBody] AddFeedbackReviewRequest request, CancellationToken cancellationToken) =>
		Ok(await cycles.AddReviewAsync(id, request, cancellationToken));

	// ---- Reviews ----

	[HttpGet("reviews")]
	public async Task<ActionResult<PagedResult<FeedbackReviewListItemDto>>> Reviews([FromQuery] FeedbackReviewQuery query, CancellationToken cancellationToken) =>
		Ok(await reviews.ListAsync(query, cancellationToken));

	[HttpGet("reviews/{id:guid}")]
	public async Task<ActionResult<FeedbackReviewDto>> Review(Guid id, CancellationToken cancellationToken) => Ok(await reviews.GetAsync(id, cancellationToken));

	[HttpPut("reviews/{id:guid}")]
	public async Task<ActionResult<FeedbackReviewDto>> SaveReview(Guid id, [FromBody] SaveFeedbackReviewRequest request, CancellationToken cancellationToken) =>
		Ok(await reviews.SaveAsync(id, request, cancellationToken));

	[HttpPost("reviews/{id:guid}/share")]
	public async Task<ActionResult<FeedbackReviewDto>> Share(Guid id, CancellationToken cancellationToken) => Ok(await reviews.ShareAsync(id, cancellationToken));

	[HttpPost("reviews/{id:guid}/acknowledge")]
	public async Task<ActionResult<FeedbackReviewDto>> Acknowledge(Guid id, CancellationToken cancellationToken) => Ok(await reviews.AcknowledgeAsync(id, cancellationToken));

	[HttpPost("reviews/{id:guid}/comments")]
	public async Task<ActionResult<FeedbackCommentDto>> Comment(Guid id, [FromBody] AddFeedbackCommentRequest request, CancellationToken cancellationToken) =>
		Ok(await reviews.AddCommentAsync(id, request, cancellationToken));

	[HttpPut("reviews/{id:guid}/reviewer")]
	[HasPermission(QuorumPermissions.Feedback.Configurar)]
	public async Task<ActionResult<FeedbackReviewDto>> Reassign(Guid id, [FromBody] ReassignFeedbackReviewRequest request, CancellationToken cancellationToken) =>
		Ok(await reviews.ReassignAsync(id, request, cancellationToken));

	[HttpDelete("reviews/{id:guid}")]
	[HasPermission(QuorumPermissions.Feedback.Configurar)]
	public async Task<IActionResult> DeleteReview(Guid id, CancellationToken cancellationToken)
	{
		await reviews.DeleteAsync(id, cancellationToken);
		return NoContent();
	}

	[HttpGet("people/{personId:guid}/history")]
	public async Task<ActionResult<FeedbackHistoryDto>> History(Guid personId, CancellationToken cancellationToken) =>
		Ok(await reviews.HistoryAsync(personId, cancellationToken));
}
