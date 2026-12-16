using FluentValidation;
using Quorum.Contracts.Communication;

namespace Quorum.Services.Communication;

public sealed class CreatePostRequestValidator : AbstractValidator<CreatePostRequest>
{
	public CreatePostRequestValidator()
	{
		RuleFor(x => x.ChannelId).NotEmpty().WithMessage("Elegí el canal.");
		RuleFor(x => x.Title).MaximumLength(WallLimits.TitleMaxLength).WithMessage($"El título admite hasta {WallLimits.TitleMaxLength} caracteres.");
		RuleFor(x => x.Body).NotEmpty().WithMessage("Escribí algo para publicar.")
			.MaximumLength(WallLimits.BodyMaxLength).WithMessage($"La publicación admite hasta {WallLimits.BodyMaxLength} caracteres.");
		RuleFor(x => x.AttachmentFileIds).Must(f => f.Count <= WallLimits.MaxAttachmentsPerPost)
			.WithMessage($"Se pueden adjuntar hasta {WallLimits.MaxAttachmentsPerPost} archivos.");
	}
}

public sealed class UpdatePostRequestValidator : AbstractValidator<UpdatePostRequest>
{
	public UpdatePostRequestValidator()
	{
		RuleFor(x => x.Title).MaximumLength(WallLimits.TitleMaxLength).WithMessage($"El título admite hasta {WallLimits.TitleMaxLength} caracteres.");
		RuleFor(x => x.Body).NotEmpty().WithMessage("Escribí algo para publicar.")
			.MaximumLength(WallLimits.BodyMaxLength).WithMessage($"La publicación admite hasta {WallLimits.BodyMaxLength} caracteres.");
	}
}

public sealed class CreateCommentRequestValidator : AbstractValidator<CreateCommentRequest>
{
	public CreateCommentRequestValidator()
	{
		RuleFor(x => x.Body).NotEmpty().WithMessage("Escribí el comentario.")
			.MaximumLength(WallLimits.CommentMaxLength).WithMessage($"El comentario admite hasta {WallLimits.CommentMaxLength} caracteres.");
	}
}

public sealed class UpdateCommentRequestValidator : AbstractValidator<UpdateCommentRequest>
{
	public UpdateCommentRequestValidator()
	{
		RuleFor(x => x.Body).NotEmpty().WithMessage("Escribí el comentario.")
			.MaximumLength(WallLimits.CommentMaxLength).WithMessage($"El comentario admite hasta {WallLimits.CommentMaxLength} caracteres.");
	}
}

public sealed class ToggleReactionRequestValidator : AbstractValidator<ToggleReactionRequest>
{
	public ToggleReactionRequestValidator()
	{
		RuleFor(x => x.Emoji).NotEmpty().WithMessage("Elegí una reacción.");
	}
}
