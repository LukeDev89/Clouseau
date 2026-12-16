using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Quorum.Contracts.Comun;
using Quorum.Contracts.Errores;
using Quorum.Contracts.Feedback;
using Quorum.Contracts.Seguridad;
using Quorum.IntegrationTests.Infraestructura;
using Quorum.Model.Comunicacion;
using Quorum.Testing;

namespace Quorum.IntegrationTests.Feedback;

[Collection(ApiCollection.Name)]
public class FeedbackTests(ApiFixture fixture)
{
	private readonly QuorumApiFactory _api = fixture.Api;

	private async Task<FeedbackCycleDto> OpenCycleAsync(HttpClient admin)
	{
		await admin.PostOkAsync<List<FeedbackCategoryDto>>("/api/feedback/categories/defaults");
		var cycle = await admin.PostOkAsync<FeedbackCycleDto>("/api/feedback/cycles",
			new SaveFeedbackCycleRequest { Name = TestData.Unique("Ciclo"), StartDate = new DateOnly(2026, 1, 1), EndDate = new DateOnly(2026, 6, 30) });
		Assert.Equal(FeedbackCycleState.Draft, cycle.State);
		var opened = await admin.PostOkAsync<OpenFeedbackCycleResult>($"/api/feedback/cycles/{cycle.Id}/open");
		Assert.Equal(FeedbackCycleState.Open, opened.Cycle.State);
		Assert.True(opened.Created > 0);
		return opened.Cycle;
	}

	private static async Task<List<SaveFeedbackScore>> AllScoresAsync(HttpClient client, int rating)
	{
		var categories = await client.GetOkAsync<List<FeedbackCategoryDto>>("/api/feedback/categories");
		return categories.SelectMany(c => c.Criteria).Where(c => c.IsActive)
			.Select(c => new SaveFeedbackScore { CriterionId = c.Id, Rating = rating, Comment = "Bien" }).ToList();
	}

	private async Task<List<Notification>> NotificationsAsync(Guid userId, string kind) =>
		await _api.WithDbAsync(db => db.Set<Notification>().Where(n => n.UserId == userId && n.Kind == kind).ToListAsync());

	[Fact]
	public async Task Review_flow_respects_visibility_from_draft_to_acknowledgement()
	{
		var (manager, managerUser) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.GestorDeProyectos));
		var (person, personUser) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db, managerId: manager.Id));
		var (_, otherUser) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db));
		var admin = await _api.AdminAsync();
		var cycle = await OpenCycleAsync(admin);

		// The reviewer was notified that the cycle opened.
		Assert.NotEmpty(await NotificationsAsync(managerUser.Id, "feedback.cycleOpened"));

		var (managerClient, _) = await _api.LoginAsync(managerUser.UserName, TestData.DefaultPassword);
		var (personClient, _) = await _api.LoginAsync(personUser.UserName, TestData.DefaultPassword);
		var (otherClient, _) = await _api.LoginAsync(otherUser.UserName, TestData.DefaultPassword);

		var toReview = await managerClient.GetOkAsync<PagedResult<FeedbackReviewListItemDto>>($"/api/feedback/reviews?scope=ToReview&cycleId={cycle.Id}");
		var item = Assert.Single(toReview.Items, r => r.PersonId == person.Id);
		Assert.Equal(manager.Id, item.ReviewerPersonId);
		Assert.Equal(FeedbackReviewState.Pending, item.State);

		// While it is a draft the person evaluated does not see it.
		var aboutMe = await personClient.GetOkAsync<PagedResult<FeedbackReviewListItemDto>>($"/api/feedback/reviews?scope=AboutMe&cycleId={cycle.Id}");
		Assert.Empty(aboutMe.Items);
		Assert.Equal(HttpStatusCode.NotFound, (await personClient.GetAsync($"/api/feedback/reviews/{item.Id}")).StatusCode);

		// Sharing requires every active criterion rated.
		var scores = await AllScoresAsync(managerClient, 3);
		var partial = await managerClient.PutOkAsync<FeedbackReviewDto>($"/api/feedback/reviews/{item.Id}",
			new SaveFeedbackReviewRequest { Scores = scores.Skip(1).ToList(), Strengths = "Compromiso" });
		Assert.Equal(FeedbackReviewState.InProgress, partial.State);
		await Problemas.AssertProblemaAsync(await managerClient.PostAsJsonAsync($"/api/feedback/reviews/{item.Id}/share", new { }), HttpStatusCode.Conflict, ErrorCodes.Feedback.IncompleteReview);

		var full = await managerClient.PutOkAsync<FeedbackReviewDto>($"/api/feedback/reviews/{item.Id}",
			new SaveFeedbackReviewRequest { Scores = scores, Strengths = "Compromiso", Improvements = "Documentar", Goals = "Liderar un módulo" });
		Assert.Equal(3m, full.Average);
		var shared = await managerClient.PostOkAsync<FeedbackReviewDto>($"/api/feedback/reviews/{item.Id}/share");
		Assert.Equal(FeedbackReviewState.Shared, shared.State);
		Assert.NotEmpty(await NotificationsAsync(personUser.Id, "feedback.reviewShared"));

		// Once shared it can no longer be edited.
		await Problemas.AssertProblemaAsync(
			await managerClient.PutAsJsonAsync($"/api/feedback/reviews/{item.Id}", new SaveFeedbackReviewRequest { Scores = scores }),
			HttpStatusCode.Conflict, ErrorCodes.Feedback.ReviewNotEditable);

		// The person sees it, comments and acknowledges it; somebody else does not see it.
		var mine = await personClient.GetOkAsync<FeedbackReviewDto>($"/api/feedback/reviews/{item.Id}");
		Assert.True(mine.Can.Acknowledge);
		Assert.False(mine.Can.Edit);
		Assert.Equal(HttpStatusCode.NotFound, (await otherClient.GetAsync($"/api/feedback/reviews/{item.Id}")).StatusCode);

		var comment = await personClient.PostOkAsync<FeedbackCommentDto>($"/api/feedback/reviews/{item.Id}/comments", new AddFeedbackCommentRequest { Body = "Gracias por la devolución" });
		Assert.True(comment.IsMine);
		Assert.Single((await managerClient.GetOkAsync<FeedbackReviewDto>($"/api/feedback/reviews/{item.Id}")).Comments);
		Assert.NotEmpty(await NotificationsAsync(managerUser.Id, "feedback.comment"));

		Assert.Equal(HttpStatusCode.Forbidden, (await managerClient.PostAsJsonAsync($"/api/feedback/reviews/{item.Id}/acknowledge", new { })).StatusCode);
		var acknowledged = await personClient.PostOkAsync<FeedbackReviewDto>($"/api/feedback/reviews/{item.Id}/acknowledge");
		Assert.Equal(FeedbackReviewState.Acknowledged, acknowledged.State);

		// History with the evolution by category.
		var history = await personClient.GetOkAsync<FeedbackHistoryDto>($"/api/feedback/people/{person.Id}/history");
		var entry = Assert.Single(history.Items, h => h.CycleId == cycle.Id);
		Assert.Equal(3m, entry.Average);
		Assert.Equal(HttpStatusCode.Forbidden, (await otherClient.GetAsync($"/api/feedback/people/{person.Id}/history")).StatusCode);
	}

	[Fact]
	public async Task Hr_reassigns_the_reviewer_of_a_draft()
	{
		var (manager, _) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.GestorDeProyectos));
		var person = await _api.WithDbAsync(db => TestData.PersonAsync(db, managerId: manager.Id));
		var (newReviewer, newReviewerUser) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.GestorDeProyectos));
		var (_, hrUser) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.Rrhh));
		var admin = await _api.AdminAsync();
		var cycle = await OpenCycleAsync(admin);

		var (hr, _) = await _api.LoginAsync(hrUser.UserName, TestData.DefaultPassword);
		var all = await hr.GetOkAsync<PagedResult<FeedbackReviewListItemDto>>($"/api/feedback/reviews?cycleId={cycle.Id}&personId={person.Id}");
		var review = Assert.Single(all.Items);

		await Problemas.AssertProblemaAsync(
			await hr.PutAsJsonAsync($"/api/feedback/reviews/{review.Id}/reviewer", new ReassignFeedbackReviewRequest { ReviewerPersonId = person.Id }),
			HttpStatusCode.BadRequest, ErrorCodes.Feedback.SelfReview);
		var moved = await hr.PutOkAsync<FeedbackReviewDto>($"/api/feedback/reviews/{review.Id}/reviewer", new ReassignFeedbackReviewRequest { ReviewerPersonId = newReviewer.Id });
		Assert.Equal(newReviewer.Id, moved.ReviewerPersonId);

		var (reviewerClient, _) = await _api.LoginAsync(newReviewerUser.UserName, TestData.DefaultPassword);
		var toReview = await reviewerClient.GetOkAsync<PagedResult<FeedbackReviewListItemDto>>($"/api/feedback/reviews?scope=ToReview&cycleId={cycle.Id}");
		Assert.Contains(toReview.Items, r => r.Id == review.Id);
	}

	[Fact]
	public async Task Cycle_rules_and_catalog_require_permissions()
	{
		var (_, collaboratorUser) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db));
		var noRoleUser = await _api.WithDbAsync(db => TestData.UserAsync(db, roles: []));
		var (collaborator, _) = await _api.LoginAsync(collaboratorUser.UserName, TestData.DefaultPassword);
		var (noRole, _) = await _api.LoginAsync(noRoleUser.UserName, TestData.DefaultPassword);

		var request = new SaveFeedbackCycleRequest { Name = TestData.Unique("Ciclo"), StartDate = new DateOnly(2026, 1, 1), EndDate = new DateOnly(2026, 6, 30) };
		Assert.Equal(HttpStatusCode.Forbidden, (await collaborator.PostAsJsonAsync("/api/feedback/cycles", request)).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await collaborator.PostAsJsonAsync("/api/feedback/categories", new SaveFeedbackCategoryRequest { Name = "X" })).StatusCode);
		Assert.Equal(HttpStatusCode.OK, (await collaborator.GetAsync("/api/feedback/summary")).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await noRole.GetAsync("/api/feedback/summary")).StatusCode);

		var admin = await _api.AdminAsync();
		var draft = await admin.PostOkAsync<FeedbackCycleDto>("/api/feedback/cycles", request);
		await Problemas.AssertProblemaAsync(await admin.PostAsJsonAsync($"/api/feedback/cycles/{draft.Id}/close", new { }), HttpStatusCode.Conflict, ErrorCodes.Feedback.InvalidCycleState);
		Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/feedback/cycles/{draft.Id}")).StatusCode);

		var category = await admin.PostOkAsync<FeedbackCategoryDto>("/api/feedback/categories", new SaveFeedbackCategoryRequest { Name = TestData.Unique("Categoria") });
		await Problemas.AssertProblemaAsync(
			await admin.PostAsJsonAsync("/api/feedback/categories", new SaveFeedbackCategoryRequest { Name = category.Name.ToUpperInvariant() }),
			HttpStatusCode.Conflict, ErrorCodes.Feedback.DuplicateName);
		Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/feedback/categories/{category.Id}")).StatusCode);
	}
}
