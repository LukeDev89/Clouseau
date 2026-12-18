using Quorum.Contracts.Feedback;
using Quorum.Model.Feedback;

namespace Quorum.Services.Feedback;

/// <summary>Who is looking at a review, relative to it.</summary>
public sealed record FeedbackReviewAccess(bool IsAdministrator, bool CanConfigure, bool IsReviewer, bool IsSubject, bool IsTeamManager);

/// <summary>Pure feedback rules (unit tested): visibility, allowed actions, completeness, averages and the plan of reviews of a cycle.</summary>
public static class FeedbackRules
{
	public static bool IsShared(FeedbackReviewStatus status) => status is FeedbackReviewStatus.Shared or FeedbackReviewStatus.Acknowledged;

	public static bool IsDraft(FeedbackReviewStatus status) => status is FeedbackReviewStatus.Pending or FeedbackReviewStatus.InProgress;

	/// <summary>
	/// The person evaluated sees only shared reviews; the reviewer sees the ones assigned to them; a manager with Feedback.Evaluate sees the
	/// ones of their people; HR (Feedback.Configure) and the administrator see everything.
	/// </summary>
	public static bool CanSee(FeedbackReviewAccess access, FeedbackReviewStatus status) =>
		access.IsAdministrator || access.CanConfigure || access.IsReviewer || access.IsTeamManager || (access.IsSubject && IsShared(status));

	public static FeedbackReviewPermissions Permissions(FeedbackReviewAccess access, FeedbackCycleStatus cycle, FeedbackReviewStatus status)
	{
		var writer = access.IsReviewer || access.IsAdministrator;
		var edit = writer && cycle == FeedbackCycleStatus.Open && IsDraft(status);
		var comment = access.IsReviewer || access.IsAdministrator || access.CanConfigure || (access.IsSubject && IsShared(status));
		var reassign = (access.CanConfigure || access.IsAdministrator) && cycle != FeedbackCycleStatus.Closed && IsDraft(status);
		return new FeedbackReviewPermissions(edit, edit, access.IsSubject && status == FeedbackReviewStatus.Shared, comment, reassign);
	}

	/// <summary>Average of the ratings (1 to 4) with two decimals; null without ratings.</summary>
	public static decimal? Average(IEnumerable<int> ratings)
	{
		var list = ratings.ToList();
		return list.Count == 0 ? null : Math.Round((decimal)list.Sum() / list.Count, 2, MidpointRounding.AwayFromZero);
	}

	/// <summary>Active criteria without a rating: a review is shared only when every active criterion is rated.</summary>
	public static IReadOnlyList<Guid> MissingCriteria(IEnumerable<Guid> activeCriteria, IEnumerable<Guid> ratedCriteria)
	{
		var rated = ratedCriteria.ToHashSet();
		return activeCriteria.Where(c => !rated.Contains(c)).ToList();
	}

	public static bool CanChangeCycle(FeedbackCycleStatus from, FeedbackCycleStatus to) => (from, to) switch
	{
		(FeedbackCycleStatus.Draft, FeedbackCycleStatus.Open) => true,
		(FeedbackCycleStatus.Open, FeedbackCycleStatus.Closed) => true,
		(FeedbackCycleStatus.Closed, FeedbackCycleStatus.Open) => true,
		_ => false,
	};

	/// <summary>Person to review when a cycle opens.</summary>
	public sealed record Candidate(Guid PersonId, Guid? ManagerId, bool IsActive);

	/// <summary>
	/// One review per active person with an active manager as reviewer, skipping people that already have a review in the cycle. People
	/// whose manager is missing or inactive are returned apart so HR can assign a reviewer by hand.
	/// </summary>
	public static (IReadOnlyList<(Guid PersonId, Guid ReviewerId)> ToCreate, IReadOnlyList<Guid> WithoutReviewer) PlanReviews(
		IReadOnlyCollection<Candidate> people, IReadOnlySet<Guid> alreadyReviewed)
	{
		var active = people.Where(p => p.IsActive).Select(p => p.PersonId).ToHashSet();
		var create = new List<(Guid, Guid)>();
		var without = new List<Guid>();
		foreach (var person in people.Where(p => p.IsActive && !alreadyReviewed.Contains(p.PersonId)))
		{
			if (person.ManagerId is { } manager && manager != person.PersonId && active.Contains(manager))
				create.Add((person.PersonId, manager));
			else
				without.Add(person.PersonId);
		}
		return (create, without);
	}

	public static FeedbackCycleState ToState(this FeedbackCycleStatus status) => (FeedbackCycleState)(int)status;

	public static FeedbackReviewState ToState(this FeedbackReviewStatus status) => (FeedbackReviewState)(int)status;

	public static FeedbackReviewStatus ToModel(this FeedbackReviewState state) => (FeedbackReviewStatus)(int)state;

	public static FeedbackCycleStatus ToModel(this FeedbackCycleState state) => (FeedbackCycleStatus)(int)state;
}

/// <summary>Audit actions of the feedback module.</summary>
public static class FeedbackAuditActions
{
	public const string CycleOpened = "feedback.cycleOpened";
	public const string CycleClosed = "feedback.cycleClosed";
	public const string CycleReopened = "feedback.cycleReopened";
	public const string ReviewShared = "feedback.reviewShared";
	public const string ReviewReassigned = "feedback.reviewReassigned";
	public const string ReviewDeleted = "feedback.reviewDeleted";
}

/// <summary>Notification kinds of the feedback module.</summary>
public static class FeedbackNotificationKinds
{
	public const string CycleOpened = "feedback.cycleOpened";
	public const string ReviewShared = "feedback.reviewShared";
	public const string ReviewAcknowledged = "feedback.reviewAcknowledged";
	public const string Comment = "feedback.comment";
}
