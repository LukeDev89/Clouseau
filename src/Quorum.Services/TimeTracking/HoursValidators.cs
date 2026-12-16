using FluentValidation;
using Quorum.Contracts.Errors;
using Quorum.Contracts.TimeTracking;

namespace Quorum.Services.TimeTracking;

// Messages are stable codes: the web translates them with Resources/TimeTracking.resx.

public sealed class SaveCellRequestValidator : AbstractValidator<SaveCellRequest>
{
	public SaveCellRequestValidator()
	{
		RuleFor(x => x.ProjectId).NotEmpty().WithMessage(ErrorCodes.Timesheets.RequiredField);
		RuleFor(x => x.Date).NotEmpty().WithMessage(ErrorCodes.Timesheets.RequiredField);
		RuleFor(x => x.Hours).Must(h => h == 0 || HoursFormat.IsValid(h)).WithMessage(ErrorCodes.Timesheets.InvalidHours);
		RuleFor(x => x.Comment).MaximumLength(2000);
	}
}

public sealed class WeekRowRequestValidator : AbstractValidator<WeekRowRequest>
{
	public WeekRowRequestValidator()
	{
		RuleFor(x => x.ProjectId).NotEmpty().WithMessage(ErrorCodes.Timesheets.RequiredField);
		RuleFor(x => x.WeekStart).NotEmpty().WithMessage(ErrorCodes.Timesheets.RequiredField);
	}
}

public sealed class PinRowRequestValidator : AbstractValidator<PinRowRequest>
{
	public PinRowRequestValidator() => RuleFor(x => x.ProjectId).NotEmpty().WithMessage(ErrorCodes.Timesheets.RequiredField);
}

public sealed class FillDayRequestValidator : AbstractValidator<FillDayRequest>
{
	public FillDayRequestValidator()
	{
		RuleFor(x => x.ProjectId).NotEmpty().WithMessage(ErrorCodes.Timesheets.RequiredField);
		RuleFor(x => x.Date).NotEmpty().WithMessage(ErrorCodes.Timesheets.RequiredField);
		RuleFor(x => x.Comment).MaximumLength(2000);
	}
}

public sealed class StartTimerRequestValidator : AbstractValidator<StartTimerRequest>
{
	public StartTimerRequestValidator()
	{
		RuleFor(x => x.ProjectId).NotEmpty().WithMessage(ErrorCodes.Timesheets.RequiredField);
		RuleFor(x => x.Comment).MaximumLength(2000);
	}
}

public sealed class StopTimerRequestValidator : AbstractValidator<StopTimerRequest>
{
	public StopTimerRequestValidator() => RuleFor(x => x.Comment).MaximumLength(2000);
}

public sealed class RejectTimesheetRequestValidator : AbstractValidator<RejectTimesheetRequest>
{
	public RejectTimesheetRequestValidator() =>
		RuleFor(x => x.Reason).NotEmpty().WithMessage(ErrorCodes.Timesheets.ReasonRequired).MaximumLength(1000);
}

public sealed class BatchDecisionRequestValidator : AbstractValidator<BatchDecisionRequest>
{
	public BatchDecisionRequestValidator()
	{
		RuleFor(x => x.Ids).NotEmpty().WithMessage(ErrorCodes.Timesheets.RequiredField);
		RuleFor(x => x.Ids.Count).LessThanOrEqualTo(200);
		RuleFor(x => x.Reason).MaximumLength(1000);
	}
}

public sealed class ImportHoursRequestValidator : AbstractValidator<ImportHoursRequest>
{
	public ImportHoursRequestValidator() =>
		RuleFor(x => x.Content).NotEmpty().WithMessage(ErrorCodes.Timesheets.ImportEmpty).MaximumLength(5_000_000);
}
