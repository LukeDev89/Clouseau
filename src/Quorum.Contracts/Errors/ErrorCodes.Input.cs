namespace Quorum.Contracts.Errors;

public static partial class ErrorCodes
{
	/// <summary>Input validation messages (FluentValidation rules of every module, per field).</summary>
	public static class Input
	{
		public const string AbsenceTypeRequired = "input.absenceTypeRequired";
		public const string StartDateRequired = "input.startDateRequired";
		public const string EndDateRequired = "input.endDateRequired";
		public const string EndBeforeStart = "input.endBeforeStart";
		public const string RangeTooLong = "input.rangeTooLong";
		public const string NameRequired = "input.nameRequired";
		public const string MustBePositive = "input.mustBePositive";
		public const string DaysOutOfRange = "input.daysOutOfRange";
		public const string MonthOutOfRange = "input.monthOutOfRange";
		public const string InvalidColor = "input.invalidColor";
		public const string DateRequired = "input.dateRequired";
		public const string RequestsRequired = "input.requestsRequired";
		/// <summary>Args: maximum.</summary>
		public const string RequestsLimit = "input.requestsLimit";
		public const string PersonRequired = "input.personRequired";
		public const string AdjustmentZero = "input.adjustmentZero";
		public const string AdjustmentReasonRequired = "input.adjustmentReasonRequired";
		public const string InvalidBoardProvider = "input.invalidBoardProvider";
		public const string HttpsUrlRequired = "input.httpsUrlRequired";
		public const string JiraEmailRequired = "input.jiraEmailRequired";
		/// <summary>Args: example.</summary>
		public const string InvalidCustomField = "input.invalidCustomField";
		public const string QuorumProjectRequired = "input.quorumProjectRequired";
		public const string BoardProjectRequired = "input.boardProjectRequired";
		public const string ClosedDaysOutOfRange = "input.closedDaysOutOfRange";
		public const string TitleRequired = "input.titleRequired";
		public const string InvalidStatus = "input.invalidStatus";
		public const string ContactEmailRequired = "input.contactEmailRequired";
		public const string InvalidBillingMode = "input.invalidBillingMode";
		public const string InvalidCurrency = "input.invalidCurrency";
		public const string FixedPriceAmountRequired = "input.fixedPriceAmountRequired";
		public const string RetainerFeeRequired = "input.retainerFeeRequired";
		public const string SeniorityRateRoleRequired = "input.seniorityRateRoleRequired";
		public const string ChannelRequired = "input.channelRequired";
		/// <summary>Args: maximum.</summary>
		public const string TitleTooLong = "input.titleTooLong";
		public const string PostBodyRequired = "input.postBodyRequired";
		/// <summary>Args: maximum.</summary>
		public const string PostTooLong = "input.postTooLong";
		/// <summary>Args: maximum.</summary>
		public const string TooManyAttachments = "input.tooManyAttachments";
		public const string CommentRequired = "input.commentRequired";
		/// <summary>Args: maximum.</summary>
		public const string CommentTooLong = "input.commentTooLong";
		public const string ReactionRequired = "input.reactionRequired";
		/// <summary>Args: maximum.</summary>
		public const string TooManyQuestions = "input.tooManyQuestions";
		public const string QuestionRequired = "input.questionRequired";
		/// <summary>Args: maximum.</summary>
		public const string QuestionTooLong = "input.questionTooLong";
		public const string InvalidQuestionKind = "input.invalidQuestionKind";
		public const string OptionsRequired = "input.optionsRequired";
		/// <summary>Args: maximum.</summary>
		public const string TooManyOptions = "input.tooManyOptions";
		/// <summary>Args: maximum length.</summary>
		public const string InvalidOption = "input.invalidOption";
		public const string OptionsNotAllowed = "input.optionsNotAllowed";
		public const string DuplicateCriteria = "input.duplicateCriteria";
		public const string CancellationBeforeStart = "input.cancellationBeforeStart";
		public const string ToBeforeFrom = "input.toBeforeFrom";
		public const string ExitBeforeHire = "input.exitBeforeHire";
		public const string BirthAfterHire = "input.birthAfterHire";
		public const string InvalidProvider = "input.invalidProvider";
		public const string InvalidCode = "input.invalidCode";
		public const string ClientRequiredForContract = "input.clientRequiredForContract";
		public const string MonthRequired = "input.monthRequired";
		public const string CategoryRequired = "input.categoryRequired";
		/// <summary>Args: maximum.</summary>
		public const string CategoryTooLong = "input.categoryTooLong";
		/// <summary>Args: maximum.</summary>
		public const string DescriptionTooLong = "input.descriptionTooLong";
		/// <summary>Args: maximum.</summary>
		public const string NameTooLong = "input.nameTooLong";
		public const string AmountMustBePositive = "input.amountMustBePositive";
		public const string InvalidFactorKind = "input.invalidFactorKind";
		public const string UnknownMetric = "input.unknownMetric";
		public const string WeightOutOfRange = "input.weightOutOfRange";
		public const string UnknownPermission = "input.unknownPermission";
		public const string InvalidUserName = "input.invalidUserName";
		public const string WorkingDayRequired = "input.workingDayRequired";
		public const string SameCurrencies = "input.sameCurrencies";
	}
}
