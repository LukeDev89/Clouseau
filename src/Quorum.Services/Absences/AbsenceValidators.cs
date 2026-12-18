using FluentValidation;
using Quorum.Contracts.Absences;
using Quorum.Contracts.Errors;
using Quorum.Services.Common;

namespace Quorum.Services.Absences;

public sealed class CreateAbsenceRequestValidator : AbstractValidator<CreateAbsenceRequest>
{
	public CreateAbsenceRequestValidator()
	{
		RuleFor(x => x.AbsenceTypeId).NotEmpty().WithError(ErrorCodes.Input.AbsenceTypeRequired);
		RuleFor(x => x.StartDate).NotEmpty().WithError(ErrorCodes.Input.StartDateRequired);
		RuleFor(x => x.EndDate).NotEmpty().WithError(ErrorCodes.Input.EndDateRequired)
			.GreaterThanOrEqualTo(x => x.StartDate).WithError(ErrorCodes.Input.EndBeforeStart)
			.Must((x, end) => end.DayNumber - x.StartDate.DayNumber <= 366).WithError(ErrorCodes.Input.RangeTooLong);
		RuleFor(x => x.Comment).MaximumLength(2000);
	}
}

public sealed class AbsencePreviewRequestValidator : AbstractValidator<AbsencePreviewRequest>
{
	public AbsencePreviewRequestValidator()
	{
		RuleFor(x => x.AbsenceTypeId).NotEmpty().WithError(ErrorCodes.Input.AbsenceTypeRequired);
		RuleFor(x => x.EndDate).Must((x, end) => end.DayNumber - x.StartDate.DayNumber <= 366).WithError(ErrorCodes.Input.RangeTooLong);
	}
}

public sealed class AbsenceTypeDtoValidator : AbstractValidator<AbsenceTypeDto>
{
	public AbsenceTypeDtoValidator()
	{
		RuleFor(x => x.Name).NotEmpty().WithError(ErrorCodes.Input.NameRequired).MaximumLength(100);
		RuleFor(x => x.MaxConsecutiveDays).GreaterThan(0).When(x => x.MaxConsecutiveDays is not null).WithError(ErrorCodes.Input.MustBePositive);
		RuleFor(x => x.MaxDaysPerYear).GreaterThan(0).When(x => x.MaxDaysPerYear is not null).WithError(ErrorCodes.Input.MustBePositive);
		RuleFor(x => x.AnnualAllowanceDays).InclusiveBetween(0, 365).When(x => x.AnnualAllowanceDays is not null).WithError(ErrorCodes.Input.DaysOutOfRange);
		RuleFor(x => x.AllowanceStartsMonth).InclusiveBetween(1, 12).When(x => x.AllowanceStartsMonth is not null).WithError(ErrorCodes.Input.MonthOutOfRange);
		RuleFor(x => x.HelperMessage).MaximumLength(1000);
		RuleFor(x => x.Color).Matches("^#[0-9a-fA-F]{6}$").When(x => !string.IsNullOrWhiteSpace(x.Color)).WithError(ErrorCodes.Input.InvalidColor);
	}
}

public sealed class HolidayDtoValidator : AbstractValidator<HolidayDto>
{
	public HolidayDtoValidator()
	{
		RuleFor(x => x.Date).NotEmpty().WithError(ErrorCodes.Input.DateRequired);
		RuleFor(x => x.Name).NotEmpty().WithError(ErrorCodes.Input.NameRequired).MaximumLength(200);
		RuleFor(x => x.Province).MaximumLength(100);
	}
}

public sealed class DecideAbsencesRequestValidator : AbstractValidator<DecideAbsencesRequest>
{
	public DecideAbsencesRequestValidator()
	{
		RuleFor(x => x.Ids).NotEmpty().WithError(ErrorCodes.Input.RequestsRequired).Must(ids => ids.Count <= 200).WithError(ErrorCodes.Input.RequestsLimit, 200);
		RuleFor(x => x.Comment).MaximumLength(1000);
	}
}

public sealed class BulkAllowanceRequestValidator : AbstractValidator<BulkAllowanceRequest>
{
	public BulkAllowanceRequestValidator()
	{
		RuleFor(x => x.AbsenceTypeId).NotEmpty();
		RuleFor(x => x.Year).InclusiveBetween(2000, 2100);
		RuleFor(x => x.AllowanceDays).InclusiveBetween(0, 365).WithError(ErrorCodes.Input.DaysOutOfRange);
	}
}

public sealed class CarryOverRequestValidator : AbstractValidator<CarryOverRequest>
{
	public CarryOverRequestValidator()
	{
		RuleFor(x => x.AbsenceTypeId).NotEmpty();
		RuleFor(x => x.FromYear).InclusiveBetween(2000, 2099);
		RuleFor(x => x.MaxDays).GreaterThanOrEqualTo(0).When(x => x.MaxDays is not null);
	}
}

public sealed class BalanceAdjustmentRequestValidator : AbstractValidator<BalanceAdjustmentRequest>
{
	public BalanceAdjustmentRequestValidator()
	{
		RuleFor(x => x.PersonId).NotEmpty().WithError(ErrorCodes.Input.PersonRequired);
		RuleFor(x => x.AbsenceTypeId).NotEmpty();
		RuleFor(x => x.Year).InclusiveBetween(2000, 2100);
		RuleFor(x => x.Days).NotEqual(0).WithError(ErrorCodes.Input.AdjustmentZero).InclusiveBetween(-365, 365);
		RuleFor(x => x.Note).NotEmpty().WithError(ErrorCodes.Input.AdjustmentReasonRequired).MaximumLength(500);
	}
}
