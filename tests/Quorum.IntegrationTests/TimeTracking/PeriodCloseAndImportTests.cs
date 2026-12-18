using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Quorum.Contracts.Errors;
using Quorum.Contracts.TimeTracking;
using Quorum.Contracts.Security;
using Quorum.IntegrationTests.Infrastructure;
using Quorum.Model.Communication;
using Quorum.Model.TimeTracking;
using Quorum.Services.TimeTracking;
using Quorum.Testing;
using static Quorum.IntegrationTests.TimeTracking.HoursTestKit;

namespace Quorum.IntegrationTests.TimeTracking;

[Collection(ApiCollection.Name)]
public class PeriodCloseAndImportTests(ApiFixture fixture)
{
	private readonly QuorumApiFactory _api = fixture.Api;

	[Fact]
	public async Task Closed_month_cannot_be_edited_until_reopened()
	{
		// A month far in the past so no other test logs hours in it.
		const int year = 2025;
		const int month = 3;
		var finance = await MemberAsync(_api, role: QuorumPermissions.Roles.Finance);
		var me = await MemberAsync(_api);
		var project = await ProjectAsync(_api, null, me.Person.Id);
		var day = new DateOnly(year, month, 10);
		await SaveOkAsync(me.Client, project.Id, day, 8m);

		Assert.Equal(HttpStatusCode.Forbidden, (await me.Client.PostAsync($"/api/hours/periods/{year}/{month}/close", null)).StatusCode);

		var summary = (await finance.Client.GetFromJsonAsync<PeriodSummaryDto>($"/api/hours/periods/{year}/{month}"))!;
		Assert.Contains(summary.Pending, p => p.PersonId == me.Person.Id && p.Status == TimesheetStates.Draft && p.Hours == 8m);
		Assert.Contains(summary.Pending, p => p.PersonId == me.Person.Id && p.Status == TimesheetStates.Missing);

		var close = await finance.Client.PostAsync($"/api/hours/periods/{year}/{month}/close", null);
		Assert.True(close.IsSuccessStatusCode, await close.Content.ReadAsStringAsync());
		Assert.True((await close.Content.ReadFromJsonAsync<PeriodDto>())!.IsClosed);
		await Problems.AssertProblemAsync(await finance.Client.PostAsync($"/api/hours/periods/{year}/{month}/close", null), HttpStatusCode.Conflict, ErrorCodes.Timesheets.PeriodAlreadyClosed);
		await Problems.AssertProblemAsync(await SaveAsync(me.Client, project.Id, day, 4m), HttpStatusCode.Conflict, ErrorCodes.Timesheets.PeriodClosed);
		Assert.True((await WeekAsync(me.Client, day)).Days.Single(d => d.Date == day).IsClosed);

		var periods = (await finance.Client.GetFromJsonAsync<List<PeriodDto>>($"/api/hours/periods?year={year}"))!;
		Assert.Equal(12, periods.Count);
		Assert.True(periods[month - 1].IsClosed);

		var reopen = await finance.Client.PostAsync($"/api/hours/periods/{year}/{month}/reopen", null);
		Assert.True(reopen.IsSuccessStatusCode);
		await SaveOkAsync(me.Client, project.Id, day, 4m);
		await Problems.AssertProblemAsync(await finance.Client.PostAsync($"/api/hours/periods/{year}/{month}/reopen", null), HttpStatusCode.Conflict, ErrorCodes.Timesheets.PeriodNotClosed);
	}

	[Fact]
	public async Task Import_previews_errors_per_row_and_imports_the_valid_ones()
	{
		var admin = await _api.AdminAsync();
		var me = await MemberAsync(_api);
		var project = await ProjectAsync(_api, null, me.Person.Id);
		var task = await WorkItemAsync(_api, project.Id, me.Person.Id);
		var monday = LastMonday(_api);
		var csv = string.Join('\n',
			"Fecha;Persona;Proyecto;Tarea;Actividad;Horas;Comentario",
			$"{monday:yyyy-MM-dd};{me.Person.Email};{project.Code};{task.ExternalKey};Desarrollo;3,5;Importado",
			$"{monday:dd/MM/yyyy};{me.Person.Email};{project.Code};;;1:30;",
			$"99/99/2026;nadie@quorum.test;NOEXISTE;;Inventada;1.1;",
			$"{monday:yyyy-MM-dd};{me.Person.Email};{project.Code};;Reunión;1;");

		var preview = await admin.PostAsJsonAsync("/api/hours/import/preview", new ImportHoursRequest { Content = csv });
		Assert.True(preview.IsSuccessStatusCode, await preview.Content.ReadAsStringAsync());
		var result = (await preview.Content.ReadFromJsonAsync<ImportResultDto>())!;
		Assert.Equal(4, result.TotalRows);
		Assert.Equal(2, result.ValidRows);
		Assert.False(result.Imported);
		var bad = result.Rows.Single(r => r.Line == 4);
		Assert.Equal(
			[ErrorCodes.TimesheetImport.InvalidDate, ErrorCodes.TimesheetImport.PersonNotFound, ErrorCodes.TimesheetImport.ProjectNotFound, ErrorCodes.TimesheetImport.ActivityNotFound, ErrorCodes.TimesheetImport.InvalidHours],
			bad.Errors);
		Assert.Equal([ErrorCodes.Timesheets.CommentRequired], result.Rows.Single(r => r.Line == 5).Errors);
		Assert.Equal(0, await _api.WithDbAsync(db => db.Set<TimeEntry>().CountAsync(e => e.PersonId == me.Person.Id)));

		var import = await admin.PostAsJsonAsync("/api/hours/import", new ImportHoursRequest { Content = csv });
		var imported = (await import.Content.ReadFromJsonAsync<ImportResultDto>())!;
		Assert.Equal(2, imported.ImportedRows);
		var week = await WeekAsync(me.Client, monday);
		Assert.Equal(5m, week.TotalHours);
		Assert.Equal("Importado", week.Rows.Single(r => r.WorkItemId == task.Id).Cells[0].Comment);
	}

	[Fact]
	public async Task Import_requires_permission_and_sees_only_visible_people()
	{
		var me = await MemberAsync(_api);
		var csv = $"{LastMonday(_api):yyyy-MM-dd};{me.Person.Email};X;;;1;";
		Assert.Equal(HttpStatusCode.Forbidden, (await me.Client.PostAsJsonAsync("/api/hours/import/preview", new ImportHoursRequest { Content = csv })).StatusCode);
		await Problems.AssertProblemAsync(
			await (await _api.AdminAsync()).PostAsJsonAsync("/api/hours/import/preview", new ImportHoursRequest { Content = "Fecha;Persona\n" }), HttpStatusCode.BadRequest, ErrorCodes.Timesheets.ImportEmpty);
	}

	[Fact]
	public async Task Reminders_go_out_once_to_who_is_missing_hours()
	{
		var me = await MemberAsync(_api);
		var complete = await MemberAsync(_api);
		var project = await ProjectAsync(_api, null, me.Person.Id, complete.Person.Id);
		// Tuesday 14 July 2026 at 12:00 in Buenos Aires: Monday 13 must be complete.
		var monday = new DateOnly(2026, 7, 13);
		var now = _api.Clock.GetUtcNow();
		try
		{
			_api.Clock.Set(new DateTimeOffset(2026, 7, 14, 23, 0, 0, TimeSpan.Zero));
			await SaveOkAsync(me.Client, project.Id, monday, 5m);
			await SaveOkAsync(complete.Client, project.Id, monday, 8m);
		}
		finally
		{
			_api.Clock.Set(now);
		}

		await using var scope = _api.Services.CreateAsyncScope();
		var reminders = scope.ServiceProvider.GetRequiredService<IHoursReminderService>();
		await reminders.RunAsync(new DateTimeOffset(2026, 7, 14, 15, 0, 0, TimeSpan.Zero));
		await reminders.RunAsync(new DateTimeOffset(2026, 7, 14, 18, 0, 0, TimeSpan.Zero));
		var mine = await _api.WithDbAsync(db => db.Set<Notification>().Where(n => n.UserId == me.User.Id && n.Kind == HoursReminderService.KindIncomplete).ToListAsync());
		Assert.Single(mine);
		Assert.Contains("13/07", mine[0].Body);
		Assert.False(await _api.WithDbAsync(db => db.Set<Notification>().AnyAsync(n => n.UserId == complete.User.Id && n.Kind == HoursReminderService.KindIncomplete)));

		// Friday afternoon: send the week (only who did not).
		await SubmitAsyncAt(complete, monday);
		await reminders.RunAsync(new DateTimeOffset(2026, 7, 17, 20, 0, 0, TimeSpan.Zero));
		Assert.True(await _api.WithDbAsync(db => db.Set<Notification>().AnyAsync(n => n.UserId == me.User.Id && n.Kind == HoursReminderService.KindSubmit)));
		Assert.False(await _api.WithDbAsync(db => db.Set<Notification>().AnyAsync(n => n.UserId == complete.User.Id && n.Kind == HoursReminderService.KindSubmit)));
	}

	private async Task SubmitAsyncAt(Member member, DateOnly monday)
	{
		var response = await member.Client.PostAsJsonAsync("/api/hours/week/submit", new WeekRequest { WeekStart = monday });
		Assert.True(response.IsSuccessStatusCode);
	}

	[Fact]
	public async Task Overtime_calculator_counts_excess_and_non_working_days()
	{
		var me = await MemberAsync(_api);
		var project = await ProjectAsync(_api, null, me.Person.Id);
		var monday = LastMonday(_api);
		await SaveOkAsync(me.Client, project.Id, monday, 10m);
		await SaveOkAsync(me.Client, project.Id, monday.AddDays(5), 3m);

		await using var scope = _api.Services.CreateAsyncScope();
		var result = await scope.ServiceProvider.GetRequiredService<IOvertimeCalculator>().CalculateAsync([me.Person.Id], monday, monday.AddDays(6));
		var summary = result[me.Person.Id];
		Assert.Equal(13m, summary.LoggedHours);
		// Monday may be a holiday in the seed: then all 10 hours are overtime.
		var expected = summary.Days.Single(d => d.Date == monday).IsWorkingDay ? 2m + 3m : 13m;
		Assert.Equal(expected, summary.OvertimeHours);
	}
}
