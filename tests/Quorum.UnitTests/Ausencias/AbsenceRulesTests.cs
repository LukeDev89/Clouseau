using Quorum.Contracts.Errores;
using Quorum.Model.Ausencias;
using Quorum.Services.Ausencias;

namespace Quorum.UnitTests.Ausencias;

public class AbsenceRulesTests
{
	private static readonly DateOnly Today = new(2026, 12, 15);

	private static AbsenceRequestFacts Facts(
		DateOnly? start = null, DateOnly? end = null, bool halfDay = false, decimal days = 3, decimal used = 0, decimal? available = null,
		bool overlaps = false, bool attachment = false) =>
		new(start ?? Today.AddDays(5), end ?? Today.AddDays(7), halfDay, Today, days, used, available, overlaps, attachment);

	[Fact]
	public void A_valid_request_has_no_violation()
	{
		Assert.Null(AbsenceRules.Validate(new AbsenceType { Name = "Vacaciones" }, Facts()));
	}

	[Fact]
	public void An_inactive_type_is_rejected()
	{
		Assert.Equal(ErrorCodes.Absences.TypeInactive, AbsenceRules.Validate(new AbsenceType { IsActive = false }, Facts())?.Code);
	}

	[Fact]
	public void End_before_start_is_rejected()
	{
		Assert.Equal(ErrorCodes.Absences.InvalidRange, AbsenceRules.Validate(new AbsenceType(), Facts(Today.AddDays(5), Today.AddDays(4)))?.Code);
	}

	[Fact]
	public void Half_day_requires_a_type_that_allows_it_and_a_single_day()
	{
		var day = Today.AddDays(3);
		Assert.Equal(ErrorCodes.Absences.HalfDayNotAllowed, AbsenceRules.Validate(new AbsenceType(), Facts(day, day, halfDay: true, days: 0.5m))?.Code);
		var allows = new AbsenceType { AllowHalfDay = true };
		Assert.Equal(ErrorCodes.Absences.HalfDayNotAllowed, AbsenceRules.Validate(allows, Facts(day, day.AddDays(1), halfDay: true))?.Code);
		Assert.Null(AbsenceRules.Validate(allows, Facts(day, day, halfDay: true, days: 0.5m)));
	}

	[Fact]
	public void Past_dates_are_rejected_unless_the_type_allows_them()
	{
		var past = Facts(Today.AddDays(-3), Today.AddDays(-1));
		Assert.Equal(ErrorCodes.Absences.PastDatesNotAllowed, AbsenceRules.Validate(new AbsenceType(), past)?.Code);
		Assert.Null(AbsenceRules.Validate(new AbsenceType { Name = "Enfermedad", AllowPastDates = true }, past));
	}

	[Fact]
	public void A_range_without_working_days_is_rejected()
	{
		Assert.Equal(ErrorCodes.Absences.NoWorkingDays, AbsenceRules.Validate(new AbsenceType(), Facts(days: 0))?.Code);
	}

	[Fact]
	public void Max_consecutive_days_is_enforced()
	{
		var violation = AbsenceRules.Validate(new AbsenceType { MaxConsecutiveDays = 2 }, Facts(days: 3));
		Assert.Equal(ErrorCodes.Absences.MaxConsecutiveDaysExceeded, violation?.Code);
		Assert.Equal(2, violation!.Args[0]);
		Assert.Null(AbsenceRules.Validate(new AbsenceType { MaxConsecutiveDays = 3 }, Facts(days: 3)));
	}

	[Fact]
	public void Max_days_per_year_counts_what_was_already_used()
	{
		var type = new AbsenceType { MaxDaysPerYear = 10 };
		Assert.Null(AbsenceRules.Validate(type, Facts(days: 2, used: 8)));
		Assert.Equal(ErrorCodes.Absences.MaxDaysPerYearExceeded, AbsenceRules.Validate(type, Facts(days: 3, used: 8))?.Code);
	}

	[Fact]
	public void Insufficient_balance_is_rejected()
	{
		Assert.Equal(ErrorCodes.Absences.InsufficientBalance, AbsenceRules.Validate(new AbsenceType(), Facts(days: 5, available: 4))?.Code);
		Assert.Null(AbsenceRules.Validate(new AbsenceType(), Facts(days: 4, available: 4)));
	}

	[Fact]
	public void Overlapping_request_is_rejected()
	{
		Assert.Equal(ErrorCodes.Absences.Overlap, AbsenceRules.Validate(new AbsenceType(), Facts(overlaps: true))?.Code);
	}

	[Fact]
	public void Missing_attachment_is_rejected_when_the_type_requires_it()
	{
		var type = new AbsenceType { RequiresAttachment = true };
		Assert.Equal(ErrorCodes.Absences.AttachmentRequired, AbsenceRules.Validate(type, Facts())?.Code);
		Assert.Null(AbsenceRules.Validate(type, Facts(attachment: true)));
	}

	[Theory]
	[InlineData(2026, 12, 15, null, 2026, "2026-01-01", "2026-12-31")]
	[InlineData(2026, 12, 15, 5, 2026, "2026-05-01", "2027-04-30")]
	[InlineData(2027, 3, 10, 5, 2026, "2026-05-01", "2027-04-30")]
	[InlineData(2027, 5, 1, 5, 2027, "2027-05-01", "2028-04-30")]
	public void The_allowance_period_starts_in_the_configured_month(int y, int m, int d, int? startsMonth, int periodYear, string start, string end)
	{
		var period = AbsenceRules.PeriodFor(new DateOnly(y, m, d), startsMonth);
		Assert.Equal(periodYear, period.Year);
		Assert.Equal(DateOnly.Parse(start), period.Start);
		Assert.Equal(DateOnly.Parse(end), period.End);
	}

	[Fact]
	public void Calendar_days_include_both_ends()
	{
		Assert.Equal(10, AbsenceRules.CalendarDays(new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 10)));
		Assert.Equal(0, AbsenceRules.CalendarDays(new DateOnly(2026, 1, 2), new DateOnly(2026, 1, 1)));
	}

	[Fact]
	public void Half_day_counts_half_only_if_the_day_counts()
	{
		Assert.Equal(0.5m, AbsenceRules.ApplyHalfDay(1, true));
		Assert.Equal(0m, AbsenceRules.ApplyHalfDay(0, true));
		Assert.Equal(3m, AbsenceRules.ApplyHalfDay(3, false));
	}

	[Fact]
	public void Available_is_allowance_plus_carry_plus_adjustments_minus_used()
	{
		Assert.Equal(7m, AbsenceRules.Available(14, 3, -1, 5, 4));
	}

	[Fact]
	public void Pending_or_future_approved_requests_can_be_cancelled()
	{
		Assert.True(AbsenceRules.CanCancel(AbsenceStatus.Pending, Today.AddDays(-2), Today));
		Assert.True(AbsenceRules.CanCancel(AbsenceStatus.Approved, Today.AddDays(1), Today));
		Assert.False(AbsenceRules.CanCancel(AbsenceStatus.Approved, Today, Today));
		Assert.False(AbsenceRules.CanCancel(AbsenceStatus.Rejected, Today.AddDays(5), Today));
	}

	[Theory]
	[InlineData(5, null, 5)]
	[InlineData(5, 3, 3)]
	[InlineData(-2, null, 0)]
	public void Carry_over_never_goes_negative_and_respects_the_cap(int remaining, int? max, int expected)
	{
		Assert.Equal(expected, AbsenceRules.CarryOver(remaining, max));
	}

	[Fact]
	public void Attachments_are_detected_by_content()
	{
		Assert.Equal("application/pdf", AttachmentFormats.Detect("%PDF-1.7 xxx"u8));
		Assert.Equal("image/png", AttachmentFormats.Detect([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0]));
		Assert.Equal("image/jpeg", AttachmentFormats.Detect([0xFF, 0xD8, 0xFF, 0xE0]));
		Assert.Null(AttachmentFormats.Detect("MZ executable"u8));
	}

	[Fact]
	public void The_bundled_holiday_list_covers_2026_to_2028_without_repeated_dates()
	{
		Assert.Equal([2026, 2027, 2028], ArgentineHolidays.Years);
		var dates = ArgentineHolidays.All.Select(h => h.Date).ToList();
		Assert.Equal(dates.Count, dates.Distinct().Count());
		Assert.Contains(ArgentineHolidays.All, h => h.Date == new DateOnly(2028, 2, 29) && h.Name == "Carnaval");
		// Movable holidays falling on Thursday move to the next Monday (Law 27.399).
		Assert.Equal(DayOfWeek.Monday, new DateOnly(2028, 8, 21).DayOfWeek);
		Assert.Contains(ArgentineHolidays.All, h => h.Date == new DateOnly(2028, 8, 21));
	}
}
