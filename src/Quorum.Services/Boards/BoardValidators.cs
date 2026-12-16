using FluentValidation;
using Quorum.Contracts.Boards;
using Quorum.Contracts.Errors;
using Quorum.Services.Common;

namespace Quorum.Services.Boards;

public sealed class SaveBoardConnectionRequestValidator : AbstractValidator<SaveBoardConnectionRequest>
{
	public SaveBoardConnectionRequestValidator()
	{
		RuleFor(x => x.Name).NotEmpty().WithError(ErrorCodes.Input.NameRequired).MaximumLength(150);
		RuleFor(x => x.Provider).Must(p => BoardProviders.All.Contains(p, StringComparer.OrdinalIgnoreCase)).WithError(ErrorCodes.Input.InvalidBoardProvider);
		RuleFor(x => x.BaseUrl).Must(BoardUrls.IsValid).WithError(ErrorCodes.Input.HttpsUrlRequired)
			.MaximumLength(500);
		RuleFor(x => x.UserEmail).NotEmpty().EmailAddress().WithError(ErrorCodes.Input.JiraEmailRequired)
			.When(x => string.Equals(x.Provider, BoardProviders.Jira, StringComparison.OrdinalIgnoreCase));
		RuleFor(x => x.Token).MaximumLength(2000);
		RuleFor(x => x.SprintField).MaximumLength(100).Matches("^[A-Za-z0-9_]*$").WithError(ErrorCodes.Input.InvalidCustomField, "customfield_10020");
		RuleFor(x => x.StoryPointsField).MaximumLength(100).Matches("^[A-Za-z0-9_]*$").WithError(ErrorCodes.Input.InvalidCustomField, "customfield_10016");
	}
}

public sealed class TestBoardConnectionRequestValidator : AbstractValidator<TestBoardConnectionRequest>
{
	public TestBoardConnectionRequestValidator()
	{
		RuleFor(x => x.Provider).Must(p => BoardProviders.All.Contains(p, StringComparer.OrdinalIgnoreCase)).WithError(ErrorCodes.Input.InvalidBoardProvider);
		RuleFor(x => x.BaseUrl).Must(BoardUrls.IsValid).WithError(ErrorCodes.Input.HttpsUrlRequired);
		RuleFor(x => x.UserEmail).NotEmpty().EmailAddress().WithError(ErrorCodes.Input.JiraEmailRequired)
			.When(x => string.Equals(x.Provider, BoardProviders.Jira, StringComparison.OrdinalIgnoreCase));
	}
}

public sealed class SaveProjectBoardLinkRequestValidator : AbstractValidator<SaveProjectBoardLinkRequest>
{
	public SaveProjectBoardLinkRequestValidator()
	{
		RuleFor(x => x.ProjectId).NotEmpty().WithError(ErrorCodes.Input.QuorumProjectRequired);
		RuleFor(x => x.ExternalProjectId).NotEmpty().WithError(ErrorCodes.Input.BoardProjectRequired).MaximumLength(200);
		RuleFor(x => x.ExternalProjectName).MaximumLength(200);
		RuleFor(x => x.Filter).MaximumLength(2000);
		RuleFor(x => x.ImportClosedDays).InclusiveBetween(0, 365).WithError(ErrorCodes.Input.ClosedDaysOutOfRange);
	}
}

public sealed class SaveActivityTypeRequestValidator : AbstractValidator<SaveActivityTypeRequest>
{
	public SaveActivityTypeRequestValidator()
	{
		RuleFor(x => x.Name).NotEmpty().WithError(ErrorCodes.Input.NameRequired).MaximumLength(100);
		RuleFor(x => x.Color).MaximumLength(20).Matches("^#[0-9A-Fa-f]{3,8}$").When(x => !string.IsNullOrWhiteSpace(x.Color)).WithError(ErrorCodes.Input.InvalidColor);
	}
}

public sealed class SaveInternalTaskRequestValidator : AbstractValidator<SaveInternalTaskRequest>
{
	public SaveInternalTaskRequestValidator()
	{
		RuleFor(x => x.Title).NotEmpty().WithError(ErrorCodes.Input.TitleRequired).MaximumLength(500);
		RuleFor(x => x.Description).MaximumLength(4000);
		RuleFor(x => x.Type).MaximumLength(100);
		RuleFor(x => x.StateCategory).Must(s => s is StateCategories.ToDo or StateCategories.InProgress or StateCategories.Done).WithError(ErrorCodes.Input.InvalidStatus);
		RuleFor(x => x.OriginalEstimateHours).InclusiveBetween(0, 9999).When(x => x.OriginalEstimateHours is not null);
	}
}
