using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Quorum.Contracts.Common;
using Quorum.Contracts.Reports;
using Quorum.Contracts.Security;
using Quorum.Contracts.TimeTracking;
using Quorum.IntegrationTests.Infrastructure;
using Quorum.Model.Absences;
using Quorum.Model.TimeTracking;
using Quorum.Testing;
using static Quorum.IntegrationTests.TimeTracking.HoursTestKit;

namespace Quorum.IntegrationTests.TimeTracking;

/// <summary>
/// Worked hours (logged), absence hours (holidays and approved absences, never logged) and expected hours (workday minus absences) are told
/// apart in every total: the week, the month, the approvals list, the monthly close and the occupancy report.
/// </summary>
[Collection(ApiCollection.Name)]
public class HoursBalanceTests(ApiFixture fixture)
{
	private readonly QuorumApiFactory _api = fixture.Api;

	private Task ApprovedAbsenceAsync(Guid personId, DateOnly from, DateOnly to, bool halfDay = false) => _api.WithDbAsync(async db =>
	{
		var vacation = await db.Set<AbsenceType>().FirstAsync(t => t.Name == "Vacaciones");
		db.Add(new AbsenceRequest
		{
			PersonId = personId,
			AbsenceTypeId = vacation.Id,
			StartDate = from,
			EndDate = to,
			HalfDay = halfDay,
			Days = halfDay ? 0.5m : to.DayNumber - from.DayNumber + 1,
			Status = AbsenceStatus.Approved,
		});
		await db.SaveChangesAsync();
	});

	[Fact]
	public async Task A_week_with_absences_keeps_them_apart_from_the_worked_hours()
	{
		// A past week of September 2025 without holidays: Monday on vacation, Wednesday half a day.
		var monday = new DateOnly(2025, 9, 8);
		var manager = await MemberAsync(_api, role: QuorumPermissions.Roles.ProjectManager);
		var me = await MemberAsync(_api, manager.Person.Id);
		var project = await ProjectAsync(_api, manager.Person.Id, me.Person.Id);
		await ApprovedAbsenceAsync(me.Person.Id, monday, monday);
		await ApprovedAbsenceAsync(me.Person.Id, monday.AddDays(2), monday.AddDays(2), halfDay: true);
		await SaveOkAsync(me.Client, project.Id, monday.AddDays(1), 8m);
		await SaveOkAsync(me.Client, project.Id, monday.AddDays(2), 2m);
		await SaveOkAsync(me.Client, project.Id, monday.AddDays(3), 8m);
		await SaveOkAsync(me.Client, project.Id, monday.AddDays(4), 9m);

		var week = await WeekAsync(me.Client, monday);
		Assert.Equal([8m, 0m, 4m, 0m, 0m, 0m, 0m], week.Days.Select(d => d.AbsenceHours));
		Assert.Equal([0m, 8m, 4m, 8m, 8m, 0m, 0m], week.Days.Select(d => d.ExpectedHours));
		Assert.Equal(27m, week.TotalHours);
		Assert.Equal(28m, week.ExpectedHours);
		Assert.Equal(12m, week.AbsenceHours);
		// The vacation day is not missing; the half day with 2 of 4 hours is.
		Assert.Equal([monday.AddDays(2)], week.Days.Where(d => d.IsIncomplete).Select(d => d.Date));
		Assert.Equal("Vacaciones", week.Days[0].Detail);

		var month = (await me.Client.GetFromJsonAsync<MonthCalendarDto>("/api/hours/month?year=2025&month=9"))!;
		Assert.Equal(12m, month.AbsenceHours);
		Assert.Equal(27m, month.LoggedHours);

		await SubmitAsync(me.Client, monday);
		var list = (await manager.Client.GetFromJsonAsync<PagedResult<TimesheetSummaryDto>>($"/api/hours/timesheets?personId={me.Person.Id}"))!;
		var row = Assert.Single(list.Items);
		Assert.Equal(27m, row.TotalHours);
		Assert.Equal(28m, row.ExpectedHours);
		Assert.Equal(12m, row.AbsenceHours);

		var admin = await _api.AdminAsync();
		var occupancy = (await admin.GetFromJsonAsync<OccupancyReportDto>($"/api/reports/occupancy?from=2025-09-01&to=2025-09-30&personId={me.Person.Id}"))!;
		var september = Assert.Single(occupancy.Rows);
		Assert.Equal(12m, september.AbsenceHours);
		Assert.Equal(27m, september.Hours);
		// Capacity is the expected hours, the same as the month of My hours: the absences are not part of it.
		Assert.Equal(month.ExpectedHours, september.CapacityHours);
	}

	[Fact]
	public async Task The_monthly_close_counts_hours_by_date_and_a_vacation_week_is_not_missing()
	{
		// Week from Monday 29 September to Sunday 5 October 2025: its hours split between both months.
		var monday = new DateOnly(2025, 9, 29);
		var finance = await MemberAsync(_api, role: QuorumPermissions.Roles.Finance);
		var me = await MemberAsync(_api);
		var project = await ProjectAsync(_api, null, me.Person.Id);
		await SaveOkAsync(me.Client, project.Id, monday.AddDays(1), 8m);
		await SaveOkAsync(me.Client, project.Id, monday.AddDays(2), 6m);
		// The whole week of 20 October 2025 on vacation: nothing to log.
		var vacation = new DateOnly(2025, 10, 20);
		await ApprovedAbsenceAsync(me.Person.Id, vacation, vacation.AddDays(6));

		var periods = (await finance.Client.GetFromJsonAsync<List<PeriodDto>>("/api/hours/periods?year=2025"))!;
		var (september, october) = await _api.WithDbAsync(async db => (
			await db.Set<TimeEntry>().Where(e => e.Date >= new DateOnly(2025, 9, 1) && e.Date <= new DateOnly(2025, 9, 30)).SumAsync(e => e.Hours),
			await db.Set<TimeEntry>().Where(e => e.Date >= new DateOnly(2025, 10, 1) && e.Date <= new DateOnly(2025, 10, 31)).SumAsync(e => e.Hours)));
		Assert.Equal(september, periods[8].LoggedHours);
		Assert.Equal(october, periods[9].LoggedHours);
		Assert.True(periods[9].AbsenceHours >= 40m);

		var summary = (await finance.Client.GetFromJsonAsync<PeriodSummaryDto>("/api/hours/periods/2025/10"))!;
		var mine = summary.Pending.Where(p => p.PersonId == me.Person.Id).ToList();
		Assert.DoesNotContain(mine, p => p.WeekStart == vacation);
		Assert.Contains(mine, p => p.WeekStart == vacation.AddDays(7) && p.Status == TimesheetStates.Missing);
		Assert.Contains(mine, p => p.WeekStart == monday && p.Status == TimesheetStates.Draft && p.Hours == 14m);
	}
}
