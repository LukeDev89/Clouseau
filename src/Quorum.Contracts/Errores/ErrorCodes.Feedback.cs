namespace Quorum.Contracts.Errores;

public static partial class ErrorCodes
{
	public static class Feedback
	{
		public const string CategoryInUse = "feedback.categoryInUse";
		public const string CriterionInUse = "feedback.criterionInUse";
		public const string DuplicateName = "feedback.duplicateName";
		public const string InvalidCycleState = "feedback.invalidCycleState";
		public const string CycleNotOpen = "feedback.cycleNotOpen";
		public const string NoActiveCriteria = "feedback.noActiveCriteria";
		public const string ReviewNotEditable = "feedback.reviewNotEditable";
		public const string IncompleteReview = "feedback.incompleteReview";
		public const string NotShared = "feedback.notShared";
		public const string DuplicateReview = "feedback.duplicateReview";
		public const string SelfReview = "feedback.selfReview";
		public const string InvalidCriterion = "feedback.invalidCriterion";
	}
}
