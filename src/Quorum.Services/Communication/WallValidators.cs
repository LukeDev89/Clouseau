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
	}
}

public sealed class UpdatePostRequestValidator : AbstractValidator<UpdatePostRequest>
{
	public UpdatePostRequestValidator()
	{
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
