using Quorum.Model.Feedback;
using Quorum.Services.Feedback;

namespace Quorum.UnitTests.Feedback;

public class FeedbackRulesTests
{
	private static FeedbackReviewAccess Access(bool admin = false, bool configure = false, bool reviewer = false, bool subject = false, bool manager = false) =>
		new(admin, configure, reviewer, subject, manager);

	[Theory]
	[InlineData(FeedbackReviewStatus.Pending, false)]
	[InlineData(FeedbackReviewStatus.InProgress, false)]
	[InlineData(FeedbackReviewStatus.Shared, true)]
	[InlineData(FeedbackReviewStatus.Acknowledged, true)]
	public void Subject_sees_the_review_only_once_shared(FeedbackReviewStatus status, bool expected) =>
		Assert.Equal(expected, FeedbackRules.CanSee(Access(subject: true), status));

	[Fact]
	public void Reviewer_hr_admin_and_manager_see_drafts()
	{
		Assert.True(FeedbackRules.CanSee(Access(reviewer: true), FeedbackReviewStatus.Pending));
		Assert.True(FeedbackRules.CanSee(Access(configure: true), FeedbackReviewStatus.InProgress));
		Assert.True(FeedbackRules.CanSee(Access(admin: true), FeedbackReviewStatus.Pending));
		Assert.True(FeedbackRules.CanSee(Access(manager: true), FeedbackReviewStatus.Pending));
		Assert.False(FeedbackRules.CanSee(Access(), FeedbackReviewStatus.Shared));
	}

	[Fact]
	public void Reviewer_edits_only_drafts_of_open_cycles()
	{
		var reviewer = Access(reviewer: true);
		Assert.True(FeedbackRules.Permissions(reviewer, FeedbackCycleStatus.Open, FeedbackReviewStatus.InProgress).Edit);
		Assert.True(FeedbackRules.Permissions(reviewer, FeedbackCycleStatus.Open, FeedbackReviewStatus.Pending).Share);
		Assert.False(FeedbackRules.Permissions(reviewer, FeedbackCycleStatus.Closed, FeedbackReviewStatus.InProgress).Edit);
		Assert.False(FeedbackRules.Permissions(reviewer, FeedbackCycleStatus.Open, FeedbackReviewStatus.Shared).Edit);
		Assert.False(FeedbackRules.Permissions(reviewer, FeedbackCycleStatus.Open, FeedbackReviewStatus.Shared).Acknowledge);
	}

	[Fact]
	public void Subject_acknowledges_and_comments_a_shared_review_but_cannot_edit_it()
	{
		var subject = Access(subject: true);
		var shared = FeedbackRules.Permissions(subject, FeedbackCycleStatus.Open, FeedbackReviewStatus.Shared);
		Assert.True(shared.Acknowledge);
		Assert.True(shared.Comment);
		Assert.False(shared.Edit);
		Assert.False(shared.Reassign);
		var acknowledged = FeedbackRules.Permissions(subject, FeedbackCycleStatus.Open, FeedbackReviewStatus.Acknowledged);
		Assert.False(acknowledged.Acknowledge);
		Assert.False(FeedbackRules.Permissions(subject, FeedbackCycleStatus.Open, FeedbackReviewStatus.InProgress).Comment);
	}

	[Fact]
	public void Hr_reassigns_drafts_while_the_cycle_is_not_closed()
	{
		var hr = Access(configure: true);
		Assert.True(FeedbackRules.Permissions(hr, FeedbackCycleStatus.Open, FeedbackReviewStatus.Pending).Reassign);
		Assert.False(FeedbackRules.Permissions(hr, FeedbackCycleStatus.Closed, FeedbackReviewStatus.Pending).Reassign);
		Assert.False(FeedbackRules.Permissions(hr, FeedbackCycleStatus.Open, FeedbackReviewStatus.Shared).Reassign);
		Assert.False(FeedbackRules.Permissions(hr, FeedbackCycleStatus.Open, FeedbackReviewStatus.Pending).Edit);
	}

	[Fact]
	public void Average_rounds_to_two_decimals_and_is_null_without_ratings()
	{
		Assert.Null(FeedbackRules.Average([]));
		Assert.Equal(3m, FeedbackRules.Average([3]));
		Assert.Equal(2.67m, FeedbackRules.Average([2, 3, 3]));
		Assert.Equal(3.33m, FeedbackRules.Average([4, 3, 3]));
	}

	[Fact]
	public void Missing_criteria_are_the_active_ones_without_rating()
	{
		var a = Guid.NewGuid();
		var b = Guid.NewGuid();
		var c = Guid.NewGuid();
		Assert.Equal([b], FeedbackRules.MissingCriteria([a, b], [a, c]));
		Assert.Empty(FeedbackRules.MissingCriteria([a], [a, b]));
	}

	[Theory]
	[InlineData(FeedbackCycleStatus.Draft, FeedbackCycleStatus.Open, true)]
	[InlineData(FeedbackCycleStatus.Open, FeedbackCycleStatus.Closed, true)]
	[InlineData(FeedbackCycleStatus.Closed, FeedbackCycleStatus.Open, true)]
	[InlineData(FeedbackCycleStatus.Draft, FeedbackCycleStatus.Closed, false)]
	[InlineData(FeedbackCycleStatus.Open, FeedbackCycleStatus.Draft, false)]
	[InlineData(FeedbackCycleStatus.Open, FeedbackCycleStatus.Open, false)]
	public void Cycle_transitions(FeedbackCycleStatus from, FeedbackCycleStatus to, bool expected) =>
		Assert.Equal(expected, FeedbackRules.CanChangeCycle(from, to));

	[Fact]
	public void Plan_creates_one_review_per_active_person_with_an_active_manager()
	{
		var boss = Guid.NewGuid();
		var dev = Guid.NewGuid();
		var orphan = Guid.NewGuid();
		var inactiveBossPerson = Guid.NewGuid();
		var inactiveBoss = Guid.NewGuid();
		var gone = Guid.NewGuid();
		var already = Guid.NewGuid();
		var people = new[]
		{
			new FeedbackRules.Candidate(boss, null, true),
			new FeedbackRules.Candidate(dev, boss, true),
			new FeedbackRules.Candidate(orphan, null, true),
			new FeedbackRules.Candidate(inactiveBoss, null, false),
			new FeedbackRules.Candidate(inactiveBossPerson, inactiveBoss, true),
			new FeedbackRules.Candidate(gone, boss, false),
			new FeedbackRules.Candidate(already, boss, true),
		};

		var (create, without) = FeedbackRules.PlanReviews(people, new HashSet<Guid> { already });

		Assert.Equal([(dev, boss)], create);
		Assert.Equal(new[] { boss, orphan, inactiveBossPerson }.Order(), without.Order());
	}

	[Fact]
	public void Self_managed_person_has_no_reviewer()
	{
		var self = Guid.NewGuid();
		var (create, without) = FeedbackRules.PlanReviews([new FeedbackRules.Candidate(self, self, true)], new HashSet<Guid>());
		Assert.Empty(create);
		Assert.Equal([self], without);
	}
}
