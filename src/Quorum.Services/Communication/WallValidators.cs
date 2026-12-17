using FluentValidation;
using Quorum.Contracts.Communication;
using Quorum.Contracts.Errors;
using Quorum.Services.Common;

namespace Quorum.Services.Communication;

public sealed class CreatePostRequestValidator : AbstractValidator<CreatePostRequest>
{
	public CreatePostRequestValidator()
	{
		RuleFor(x => x.ChannelId).NotEmpty().WithError(ErrorCodes.Input.ChannelRequired);
		RuleFor(x => x.Title).MaximumLength(WallLimits.TitleMaxLength).WithError(ErrorCodes.Input.TitleTooLong, WallLimits.TitleMaxLength);
		RuleFor(x => x.Body).NotEmpty().WithError(ErrorCodes.Input.PostBodyRequired)
			.MaximumLength(WallLimits.BodyMaxLength).WithError(ErrorCodes.Input.PostTooLong, WallLimits.BodyMaxLength);
		RuleFor(x => x.AttachmentFileIds).Must(f => f.Count <= WallLimits.MaxAttachmentsPerPost)
			.WithError(ErrorCodes.Input.TooManyAttachments, WallLimits.MaxAttachmentsPerPost);
		RuleFor(x => x.Questions).Must(q => q.Count <= WallLimits.MaxQuestions).WithError(ErrorCodes.Input.TooManyQuestions, WallLimits.MaxQuestions);
		RuleForEach(x => x.Questions).SetValidator(new PostQuestionInputValidator());
	}
}

public sealed class PostQuestionInputValidator : AbstractValidator<PostQuestionInput>
{
	public PostQuestionInputValidator()
	{
		RuleFor(x => x.Text).NotEmpty().WithError(ErrorCodes.Input.QuestionRequired)
			.MaximumLength(WallLimits.QuestionMaxLength).WithError(ErrorCodes.Input.QuestionTooLong, WallLimits.QuestionMaxLength);
		RuleFor(x => x.Kind).Must(k => QuestionKinds.All.Contains(k)).WithError(ErrorCodes.Input.InvalidQuestionKind);
		When(x => QuestionKinds.IsChoice(x.Kind), () =>
		{
			RuleFor(x => x.Options).Must(o => FormRules.CleanOptions(o).Count >= 2).WithError(ErrorCodes.Input.OptionsRequired)
				.Must(o => o.Count <= WallLimits.MaxOptions).WithError(ErrorCodes.Input.TooManyOptions, WallLimits.MaxOptions)
				.Must(o => o.All(v => (v ?? string.Empty).Trim().Length <= WallLimits.OptionMaxLength)
					&& FormRules.CleanOptions(o).Distinct(StringComparer.Ordinal).Count() == FormRules.CleanOptions(o).Count)
				.WithError(ErrorCodes.Input.InvalidOption, WallLimits.OptionMaxLength);
		});
		When(x => x.Kind == QuestionKinds.Text, () =>
			RuleFor(x => x.Options).Must(o => FormRules.CleanOptions(o).Count == 0).WithError(ErrorCodes.Input.OptionsNotAllowed));
	}
}

public sealed class UpdatePostRequestValidator : AbstractValidator<UpdatePostRequest>
{
	public UpdatePostRequestValidator()
	{
		RuleFor(x => x.Questions).Must(q => q is null || q.Count <= WallLimits.MaxQuestions).WithError(ErrorCodes.Input.TooManyQuestions, WallLimits.MaxQuestions);
		RuleForEach(x => x.Questions).SetValidator(new PostQuestionInputValidator());
		RuleFor(x => x.Title).MaximumLength(WallLimits.TitleMaxLength).WithError(ErrorCodes.Input.TitleTooLong, WallLimits.TitleMaxLength);
		RuleFor(x => x.Body).NotEmpty().WithError(ErrorCodes.Input.PostBodyRequired)
			.MaximumLength(WallLimits.BodyMaxLength).WithError(ErrorCodes.Input.PostTooLong, WallLimits.BodyMaxLength);
	}
}

public sealed class CreateCommentRequestValidator : AbstractValidator<CreateCommentRequest>
{
	public CreateCommentRequestValidator()
	{
		RuleFor(x => x.Body).NotEmpty().WithError(ErrorCodes.Input.CommentRequired)
			.MaximumLength(WallLimits.CommentMaxLength).WithError(ErrorCodes.Input.CommentTooLong, WallLimits.CommentMaxLength);
	}
}

public sealed class UpdateCommentRequestValidator : AbstractValidator<UpdateCommentRequest>
{
	public UpdateCommentRequestValidator()
	{
		RuleFor(x => x.Body).NotEmpty().WithError(ErrorCodes.Input.CommentRequired)
			.MaximumLength(WallLimits.CommentMaxLength).WithError(ErrorCodes.Input.CommentTooLong, WallLimits.CommentMaxLength);
	}
}

public sealed class ToggleReactionRequestValidator : AbstractValidator<ToggleReactionRequest>
{
	public ToggleReactionRequestValidator()
	{
		RuleFor(x => x.Emoji).NotEmpty().WithError(ErrorCodes.Input.ReactionRequired);
	}
}
