using FluentValidation;
using Quorum.Contracts.Ausencias;

namespace Quorum.Services.Ausencias;

public sealed class CreateAbsenceRequestValidator : AbstractValidator<CreateAbsenceRequest>
{
	public CreateAbsenceRequestValidator()
	{
		RuleFor(x => x.AbsenceTypeId).NotEmpty().WithMessage("Elegí el tipo de ausencia.");
		RuleFor(x => x.StartDate).NotEmpty().WithMessage("Indicá la fecha de inicio.");
		RuleFor(x => x.EndDate).NotEmpty().WithMessage("Indicá la fecha de fin.")
			.GreaterThanOrEqualTo(x => x.StartDate).WithMessage("La fecha de fin no puede ser anterior a la de inicio.")
			.Must((x, end) => end.DayNumber - x.StartDate.DayNumber <= 366).WithMessage("El rango no puede superar un año.");
		RuleFor(x => x.Comment).MaximumLength(2000);
	}
}

public sealed class AbsencePreviewRequestValidator : AbstractValidator<AbsencePreviewRequest>
{
	public AbsencePreviewRequestValidator()
	{
		RuleFor(x => x.AbsenceTypeId).NotEmpty().WithMessage("Elegí el tipo de ausencia.");
		RuleFor(x => x.EndDate).Must((x, end) => end.DayNumber - x.StartDate.DayNumber <= 366).WithMessage("El rango no puede superar un año.");
	}
}

public sealed class AbsenceTypeDtoValidator : AbstractValidator<AbsenceTypeDto>
{
	public AbsenceTypeDtoValidator()
	{
		RuleFor(x => x.Name).NotEmpty().WithMessage("Indicá el nombre.").MaximumLength(100);
		RuleFor(x => x.MaxConsecutiveDays).GreaterThan(0).When(x => x.MaxConsecutiveDays is not null).WithMessage("Tiene que ser mayor a cero.");
		RuleFor(x => x.MaxDaysPerYear).GreaterThan(0).When(x => x.MaxDaysPerYear is not null).WithMessage("Tiene que ser mayor a cero.");
		RuleFor(x => x.AnnualAllowanceDays).InclusiveBetween(0, 365).When(x => x.AnnualAllowanceDays is not null).WithMessage("Entre 0 y 365 días.");
		RuleFor(x => x.AllowanceStartsMonth).InclusiveBetween(1, 12).When(x => x.AllowanceStartsMonth is not null).WithMessage("Mes entre 1 y 12.");
		RuleFor(x => x.HelperMessage).MaximumLength(1000);
		RuleFor(x => x.Color).Matches("^#[0-9a-fA-F]{6}$").When(x => !string.IsNullOrWhiteSpace(x.Color)).WithMessage("Color en formato #RRGGBB.");
	}
}

public sealed class HolidayDtoValidator : AbstractValidator<HolidayDto>
{
	public HolidayDtoValidator()
	{
		RuleFor(x => x.Date).NotEmpty().WithMessage("Indicá la fecha.");
		RuleFor(x => x.Name).NotEmpty().WithMessage("Indicá el nombre.").MaximumLength(200);
		RuleFor(x => x.Province).MaximumLength(100);
	}
}

public sealed class DecideAbsencesRequestValidator : AbstractValidator<DecideAbsencesRequest>
{
	public DecideAbsencesRequestValidator()
	{
		RuleFor(x => x.Ids).NotEmpty().WithMessage("Elegí al menos una solicitud.").Must(ids => ids.Count <= 200).WithMessage("Hasta 200 solicitudes por vez.");
		RuleFor(x => x.Comment).MaximumLength(1000);
	}
}

public sealed class BulkAllowanceRequestValidator : AbstractValidator<BulkAllowanceRequest>
{
	public BulkAllowanceRequestValidator()
	{
		RuleFor(x => x.AbsenceTypeId).NotEmpty();
		RuleFor(x => x.Year).InclusiveBetween(2000, 2100);
		RuleFor(x => x.AllowanceDays).InclusiveBetween(0, 365).WithMessage("Entre 0 y 365 días.");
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
		RuleFor(x => x.PersonId).NotEmpty().WithMessage("Elegí la persona.");
		RuleFor(x => x.AbsenceTypeId).NotEmpty();
		RuleFor(x => x.Year).InclusiveBetween(2000, 2100);
		RuleFor(x => x.Days).NotEqual(0).WithMessage("El ajuste no puede ser cero.").InclusiveBetween(-365, 365);
		RuleFor(x => x.Note).NotEmpty().WithMessage("Indicá el motivo del ajuste.").MaximumLength(500);
	}
}
