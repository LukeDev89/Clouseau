using Quorum.Contracts.Errors;
using Quorum.Contracts.TimeTracking;
using Quorum.Model.TimeTracking;
using Quorum.Model.Settings;
using Quorum.Services.TimeTracking;

namespace Quorum.UnitTests.TimeTracking;

public class HoursRulesTests
{
	private static readonly DateOnly Today = new(2026, 7, 15);

	private static EntryRuleInput Input(
		decimal hours = 2m,
		DateOnly? date = null,
		decimal other = 0m,
		string? comment = null,
		TimeEntryRules? rules = null,
		decimal expected = 8m,
		bool requiresComment = false,
		TimesheetStatus? status = TimesheetStatus.Draft,
		bool periodClosed = false,
		bool allowed = true,
		bool closedProject = false) =>
		new(date ?? Today, Today, hours, other, comment, rules ?? new TimeEntryRules(), expected, requiresComment, status, periodClosed, allowed, closedProject);

	[Fact]
	public void Valid_entry_passes() => Assert.Null(HoursRules.Evaluate(Input()));

	[Fact]
	public void Future_day_is_rejected_unless_the_company_allows_it()
	{
		Assert.Equal(ErrorCodes.Timesheets.FutureDate, HoursRules.Evaluate(Input(date: Today.AddDays(1)))?.Code);
		Assert.Null(HoursRules.Evaluate(Input(date: Today.AddDays(1), rules: new TimeEntryRules { AllowFutureDays = true })));
	}

	[Theory]
	[InlineData(0.1)]
	[InlineData(1.3)]
	[InlineData(24.25)]
	public void Hours_must_be_quarters_up_to_24(double hours) =>
		Assert.Equal(ErrorCodes.Timesheets.InvalidHours, HoursRules.Evaluate(Input(hours: (decimal)hours))?.Code);

	[Fact]
	public void The_day_cannot_exceed_the_maximum()
	{
		var rules = new TimeEntryRules { MaxHoursPerDay = 10 };
		Assert.Null(HoursRules.Evaluate(Input(hours: 2, other: 8, rules: rules)));
		var violation = HoursRules.Evaluate(Input(hours: 2.25m, other: 8, rules: rules));
		Assert.Equal(ErrorCodes.Timesheets.MaxHoursPerDay, violation?.Code);
		Assert.Equal(10m, violation?.Args[0]);
	}

	[Fact]
	public void Activity_that_requires_comment_needs_one()
	{
		Assert.Equal(ErrorCodes.Timesheets.CommentRequired, HoursRules.Evaluate(Input(requiresComment: true, comment: "  "))?.Code);
		Assert.Null(HoursRules.Evaluate(Input(requiresComment: true, comment: "Daily")));
	}

	[Fact]
	public void Overtime_comment_only_when_the_company_asks_for_it()
	{
		Assert.Null(HoursRules.Evaluate(Input(hours: 2, other: 7)));
		var rules = new TimeEntryRules { RequireCommentOnOvertime = true };
		Assert.Equal(ErrorCodes.Timesheets.OvertimeCommentRequired, HoursRules.Evaluate(Input(hours: 2, other: 7, rules: rules))?.Code);
		Assert.Null(HoursRules.Evaluate(Input(hours: 1, other: 7, rules: rules)));
	}

	[Theory]
	[InlineData(TimesheetStatus.Submitted)]
	[InlineData(TimesheetStatus.Approved)]
	public void A_submitted_or_approved_week_cannot_be_edited(TimesheetStatus status)
	{
		Assert.Equal(ErrorCodes.Timesheets.WeekLocked, HoursRules.Evaluate(Input(status: status))?.Code);
		// Not even to delete.
		Assert.Equal(ErrorCodes.Timesheets.WeekLocked, HoursRules.Evaluate(Input(hours: 0, status: status))?.Code);
	}

	[Fact]
	public void Approved_week_is_editable_if_the_company_does_not_lock_it() =>
		Assert.Null(HoursRules.Evaluate(Input(status: TimesheetStatus.Approved, rules: new TimeEntryRules { LockAfterApproval = false })));

	[Fact]
	public void Rejected_week_can_be_fixed() => Assert.Null(HoursRules.Evaluate(Input(status: TimesheetStatus.Rejected)));

	[Fact]
	public void Closed_month_cannot_be_edited() =>
		Assert.Equal(ErrorCodes.Timesheets.PeriodClosed, HoursRules.Evaluate(Input(periodClosed: true))?.Code);

	[Fact]
	public void Only_assigned_or_internal_projects()
	{
		Assert.Equal(ErrorCodes.Timesheets.ProjectNotAllowed, HoursRules.Evaluate(Input(allowed: false))?.Code);
		Assert.Equal(ErrorCodes.Timesheets.ProjectClosed, HoursRules.Evaluate(Input(closedProject: true))?.Code);
	}

	[Fact]
	public void Deleting_ignores_the_entry_rules() =>
		Assert.Null(HoursRules.Evaluate(Input(hours: 0, date: Today.AddDays(3), allowed: false, requiresComment: true)));

	[Theory]
	[InlineData("2026-07-13", "2026-07-13")]
	[InlineData("2026-07-15", "2026-07-13")]
	[InlineData("2026-07-19", "2026-07-13")]
	[InlineData("2026-07-20", "2026-07-20")]
	public void Week_starts_on_monday(string date, string monday) =>
		Assert.Equal(DateOnly.Parse(monday, System.Globalization.CultureInfo.InvariantCulture), HoursRules.WeekStartOf(DateOnly.Parse(date, System.Globalization.CultureInfo.InvariantCulture)));

	[Theory]
	[InlineData(30, 0)]
	[InlineData(60, 0.25)]
	[InlineData(449, 0.25)]
	[InlineData(1349, 0.25)]
	[InlineData(1350, 0.5)]
	[InlineData(3600, 1)]
	[InlineData(5400, 1.5)]
	[InlineData(5849, 1.5)]
	[InlineData(5850, 1.75)]
	public void Timer_rounds_to_the_nearest_quarter(long seconds, double hours) =>
		Assert.Equal((decimal)hours, HoursRules.RoundTimer(seconds));

	[Fact]
	public void Paused_timer_does_not_count_time()
	{
		var start = new DateTimeOffset(2026, 7, 15, 12, 0, 0, TimeSpan.Zero);
		var timer = new RunningTimer { StartedAt = start, AccumulatedSeconds = 600, PausedAt = start.AddMinutes(5) };
		Assert.Equal(600, HoursRules.Elapsed(timer, start.AddHours(3)));
		timer.PausedAt = null;
		Assert.Equal(600 + 3600, HoursRules.Elapsed(timer, start.AddHours(1)));
	}

	[Fact]
	public void Local_today_uses_the_company_time_zone()
	{
		// 01:00 UTC is still the previous day in Buenos Aires (UTC-3).
		var utc = new DateTimeOffset(2026, 7, 16, 1, 0, 0, TimeSpan.Zero);
		Assert.Equal(new DateOnly(2026, 7, 15), HoursRules.LocalToday(utc, "America/Argentina/Buenos_Aires"));
		Assert.Equal(new DateOnly(2026, 7, 16), HoursRules.LocalToday(utc, "Zona/Inexistente"));
	}
}
