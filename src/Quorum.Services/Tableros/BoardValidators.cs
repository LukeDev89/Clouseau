using FluentValidation;
using Quorum.Contracts.Tableros;

namespace Quorum.Services.Tableros;

public sealed class SaveBoardConnectionRequestValidator : AbstractValidator<SaveBoardConnectionRequest>
{
	public SaveBoardConnectionRequestValidator()
	{
		RuleFor(x => x.Name).NotEmpty().WithMessage("El nombre es obligatorio.").MaximumLength(150);
		RuleFor(x => x.Provider).Must(p => BoardProviders.All.Contains(p, StringComparer.OrdinalIgnoreCase)).WithMessage("Proveedor de tablero inválido.");
		RuleFor(x => x.BaseUrl).Must(BoardUrls.IsValid).WithMessage("La URL tiene que ser https (por ejemplo https://dev.azure.com/miorg o https://misitio.atlassian.net).")
			.MaximumLength(500);
		RuleFor(x => x.UserEmail).NotEmpty().EmailAddress().WithMessage("Jira pide el correo del usuario del token.")
			.When(x => string.Equals(x.Provider, BoardProviders.Jira, StringComparison.OrdinalIgnoreCase));
		RuleFor(x => x.Token).MaximumLength(2000);
		RuleFor(x => x.SprintField).MaximumLength(100).Matches("^[A-Za-z0-9_]*$").WithMessage("Campo inválido (por ejemplo customfield_10020).");
		RuleFor(x => x.StoryPointsField).MaximumLength(100).Matches("^[A-Za-z0-9_]*$").WithMessage("Campo inválido (por ejemplo customfield_10016).");
	}
}

public sealed class TestBoardConnectionRequestValidator : AbstractValidator<TestBoardConnectionRequest>
{
	public TestBoardConnectionRequestValidator()
	{
		RuleFor(x => x.Provider).Must(p => BoardProviders.All.Contains(p, StringComparer.OrdinalIgnoreCase)).WithMessage("Proveedor de tablero inválido.");
		RuleFor(x => x.BaseUrl).Must(BoardUrls.IsValid).WithMessage("La URL tiene que ser https (por ejemplo https://dev.azure.com/miorg o https://misitio.atlassian.net).");
		RuleFor(x => x.UserEmail).NotEmpty().EmailAddress().WithMessage("Jira pide el correo del usuario del token.")
			.When(x => string.Equals(x.Provider, BoardProviders.Jira, StringComparison.OrdinalIgnoreCase));
	}
}

public sealed class SaveProjectBoardLinkRequestValidator : AbstractValidator<SaveProjectBoardLinkRequest>
{
	public SaveProjectBoardLinkRequestValidator()
	{
		RuleFor(x => x.ProjectId).NotEmpty().WithMessage("Elegí el proyecto de Quorum.");
		RuleFor(x => x.ExternalProjectId).NotEmpty().WithMessage("Elegí el proyecto del tablero.").MaximumLength(200);
		RuleFor(x => x.ExternalProjectName).MaximumLength(200);
		RuleFor(x => x.Filter).MaximumLength(2000);
		RuleFor(x => x.ImportClosedDays).InclusiveBetween(0, 365).WithMessage("Los días de cerrados van de 0 a 365.");
	}
}

public sealed class SaveActivityTypeRequestValidator : AbstractValidator<SaveActivityTypeRequest>
{
	public SaveActivityTypeRequestValidator()
	{
		RuleFor(x => x.Name).NotEmpty().WithMessage("El nombre es obligatorio.").MaximumLength(100);
		RuleFor(x => x.Color).MaximumLength(20).Matches("^#[0-9A-Fa-f]{3,8}$").When(x => !string.IsNullOrWhiteSpace(x.Color)).WithMessage("Color inválido (#RRGGBB).");
	}
}

public sealed class SaveInternalTaskRequestValidator : AbstractValidator<SaveInternalTaskRequest>
{
	public SaveInternalTaskRequestValidator()
	{
		RuleFor(x => x.Title).NotEmpty().WithMessage("El título es obligatorio.").MaximumLength(500);
		RuleFor(x => x.Description).MaximumLength(4000);
		RuleFor(x => x.Type).MaximumLength(100);
		RuleFor(x => x.StateCategory).Must(s => s is StateCategories.ToDo or StateCategories.InProgress or StateCategories.Done).WithMessage("Estado inválido.");
		RuleFor(x => x.OriginalEstimateHours).InclusiveBetween(0, 9999).When(x => x.OriginalEstimateHours is not null);
	}
}
