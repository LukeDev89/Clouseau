using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Quorum.Contracts.Errores;
using Quorum.Contracts.Comun;
using Quorum.Contracts.Horas;
using Quorum.Contracts.Tableros;
using Quorum.IntegrationTests.Infraestructura;
using Quorum.Model.Horas;
using Quorum.Testing;
using static Quorum.IntegrationTests.Horas.HoursTestKit;

namespace Quorum.IntegrationTests.Horas;

[Collection(ApiCollection.Name)]
public class MyHoursTests(ApiFixture fixture)
{
	private readonly QuorumApiFactory _api = fixture.Api;

	[Fact]
	public async Task Saving_a_cell_shows_it_in_the_week_with_totals()
	{
		var me = await MemberAsync(_api);
		var project = await ProjectAsync(_api, null, me.Person.Id);
		var monday = KnownMonday;

		await SaveOkAsync(me.Client, project.Id, monday, 6m, comment: "Backend");
		await SaveOkAsync(me.Client, project.Id, monday.AddDays(1), 8m);

		var week = await WeekAsync(me.Client, monday.AddDays(3));
		Assert.Equal(monday, week.WeekStart);
		Assert.Equal(TimesheetStates.Draft, week.Status);
		Assert.True(week.CanEdit);
		var row = Assert.Single(week.Rows);
		Assert.Equal(14m, row.Total);
		Assert.Equal("Backend", row.Cells[0].Comment);
		Assert.Equal(14m, week.TotalHours);
		Assert.Equal(7, week.Days.Count);
		Assert.True(week.Days[0].IsIncomplete);
		Assert.False(week.Days[1].IsIncomplete);
		Assert.Equal("NonWorking", week.Days[6].Kind);

		// Replacing and deleting a cell.
		await SaveOkAsync(me.Client, project.Id, monday, 8m);
		await SaveOkAsync(me.Client, project.Id, monday.AddDays(1), 0m);
		week = await WeekAsync(me.Client, monday);
		Assert.Equal(8m, week.TotalHours);
		Assert.Null(week.Rows[0].Cells[0].Comment);
	}

	[Fact]
	public async Task Server_rules_reject_invalid_entries()
	{
		var me = await MemberAsync(_api);
		var mine = await ProjectAsync(_api, null, me.Person.Id);
		var foreign = await ProjectAsync(_api, null);
		var monday = LastMonday(_api);
		var meeting = await ActivityAsync(_api, "Reunión");

		await Problemas.AssertProblemaAsync(await SaveAsync(me.Client, foreign.Id, monday, 2m), HttpStatusCode.Forbidden, ErrorCodes.Timesheets.ProjectNotAllowed);
		await Problemas.AssertProblemaAsync(await SaveAsync(me.Client, mine.Id, Today(_api).AddDays(2), 2m), HttpStatusCode.BadRequest, ErrorCodes.Timesheets.FutureDate);
		await Problemas.AssertProblemaAsync(await SaveAsync(me.Client, mine.Id, monday, 1.3m), HttpStatusCode.BadRequest, ErrorCodes.Validacion);
		await Problemas.AssertProblemaAsync(await SaveAsync(me.Client, mine.Id, monday, 2m, activityId: meeting), HttpStatusCode.BadRequest, ErrorCodes.Timesheets.CommentRequired);
		await SaveOkAsync(me.Client, mine.Id, monday, 2m, activityId: meeting, comment: "Planning");
		await SaveOkAsync(me.Client, mine.Id, monday, 20m);
		await Problemas.AssertProblemaAsync(await SaveAsync(me.Client, mine.Id, monday, 5m, activityId: meeting, comment: "Más"), HttpStatusCode.BadRequest, ErrorCodes.Timesheets.MaxHoursPerDay);

		// An internal project is always allowed.
		var internalProject = await InternalProjectAsync(_api);
		await SaveOkAsync(me.Client, internalProject.Id, monday.AddDays(1), 1m);
	}

	[Fact]
	public async Task Assignment_must_be_in_force_on_the_day()
	{
		var me = await MemberAsync(_api);
		var project = await ProjectAsync(_api, null, me.Person.Id);
		var monday = LastMonday(_api);
		await _api.WithDbAsync(async db =>
		{
			var assignment = await db.Set<Quorum.Model.Proyectos.ProjectAssignment>().FirstAsync(a => a.ProjectId == project.Id);
			assignment.From = monday.AddDays(1);
			await db.SaveChangesAsync();
		});
		await Problemas.AssertProblemaAsync(await SaveAsync(me.Client, project.Id, monday, 2m), HttpStatusCode.Forbidden, ErrorCodes.Timesheets.ProjectNotAllowed);
		await SaveOkAsync(me.Client, project.Id, monday.AddDays(1), 2m);
	}

	[Fact]
	public async Task Submitted_week_cannot_be_edited()
	{
		var me = await MemberAsync(_api);
		var project = await ProjectAsync(_api, null, me.Person.Id);
		var monday = LastMonday(_api);
		await SaveOkAsync(me.Client, project.Id, monday, 8m);
		await SubmitAsync(me.Client, monday);

		var week = await WeekAsync(me.Client, monday);
		Assert.Equal(TimesheetStates.Submitted, week.Status);
		Assert.False(week.CanEdit);
		await Problemas.AssertProblemaAsync(await SaveAsync(me.Client, project.Id, monday, 4m), HttpStatusCode.Conflict, ErrorCodes.Timesheets.WeekLocked);
		await Problemas.AssertProblemaAsync(await me.Client.PostAsJsonAsync("/api/horas/week/submit", new WeekRequest { WeekStart = monday }), HttpStatusCode.Conflict, ErrorCodes.Timesheets.InvalidStatus);
	}

	[Fact]
	public async Task Rows_pins_copy_and_fill_day()
	{
		var me = await MemberAsync(_api);
		var project = await ProjectAsync(_api, null, me.Person.Id);
		var task = await WorkItemAsync(_api, project.Id, me.Person.Id);
		var development = await ActivityAsync(_api, "Desarrollo");
		var monday = KnownMonday;
		var previous = monday.AddDays(-7);

		// Last week: a task row with hours and an activity row without hours.
		await SaveOkAsync(me.Client, project.Id, previous, 3m, workItemId: task.Id);
		var add = await me.Client.PostAsJsonAsync("/api/horas/rows", new WeekRowRequest { WeekStart = previous, ProjectId = project.Id, ActivityTypeId = development });
		Assert.True(add.IsSuccessStatusCode, await add.Content.ReadAsStringAsync());
		Assert.Equal(2, (await WeekAsync(me.Client, previous)).Rows.Count);

		// Copy: rows, not hours.
		var copy = await me.Client.PostAsJsonAsync("/api/horas/week/copy-previous", new WeekRequest { WeekStart = monday });
		Assert.Equal(2, (await copy.Content.ReadFromJsonAsync<WeekActionResult>())!.Affected);
		var week = await WeekAsync(me.Client, monday);
		Assert.Equal(2, week.Rows.Count);
		Assert.Equal(0m, week.TotalHours);

		// Fill day: up to the workday in the chosen row.
		await SaveOkAsync(me.Client, project.Id, monday, 2.5m, workItemId: task.Id);
		var fill = await me.Client.PostAsJsonAsync("/api/horas/week/fill-day", new FillDayRequest { Date = monday, ProjectId = project.Id, ActivityTypeId = development });
		var filled = (await fill.Content.ReadFromJsonAsync<SaveCellResponse>())!;
		Assert.Equal(5.5m, filled.Cell.Hours);
		Assert.Equal(8m, filled.DayTotal);
		await Problemas.AssertProblemaAsync(
			await me.Client.PostAsJsonAsync("/api/horas/week/fill-day", new FillDayRequest { Date = monday, ProjectId = project.Id, ActivityTypeId = development }),
			HttpStatusCode.Conflict, ErrorCodes.Timesheets.NothingToFill);

		// Pinned rows show up in any week.
		var pin = await me.Client.PostAsJsonAsync("/api/horas/rows/pin", new PinRowRequest { ProjectId = project.Id, ActivityTypeId = development, Pinned = true });
		Assert.True(pin.IsSuccessStatusCode);
		var recent = (await me.Client.GetFromJsonAsync<List<RecentRowDto>>("/api/horas/recent-rows"))!;
		Assert.True(recent[0].IsPinned);
		Assert.Equal(development, recent[0].ActivityTypeId);
		var other = await WeekAsync(me.Client, monday.AddDays(-28));
		Assert.True(Assert.Single(other.Rows).IsPinned);

		// Removing a row deletes its hours in the week.
		var remove = await me.Client.PostAsJsonAsync("/api/horas/rows/remove", new WeekRowRequest { WeekStart = monday, ProjectId = project.Id, WorkItemId = task.Id });
		Assert.Equal(1, (await remove.Content.ReadFromJsonAsync<WeekActionResult>())!.Affected);
		week = await WeekAsync(me.Client, monday);
		Assert.Equal(5.5m, week.TotalHours);
	}

	[Fact]
	public async Task My_tasks_lists_the_assigned_items_of_the_sprint_first()
	{
		var me = await MemberAsync(_api);
		var project = await ProjectAsync(_api, null, me.Person.Id);
		var backlog = await WorkItemAsync(_api, project.Id, me.Person.Id, inSprint: false);
		var sprint = await WorkItemAsync(_api, project.Id, me.Person.Id);
		var someoneElse = await WorkItemAsync(_api, project.Id, null);

		var tasks = (await me.Client.GetFromJsonAsync<PagedResult<MyTaskDto>>("/api/boards/my-tasks"))!.Items;
		Assert.Equal([sprint.Id, backlog.Id], tasks.Select(t => t.Id));
		Assert.True(tasks[0].InCurrentSprint);
		Assert.DoesNotContain(tasks, t => t.Id == someoneElse.Id);

		var search = (await me.Client.GetFromJsonAsync<PagedResult<MyTaskDto>>($"/api/boards/my-tasks?search={backlog.ExternalKey}"))!.Items;
		Assert.Equal(backlog.Id, Assert.Single(search).Id);

		// A task assigned to the person in a project where they cannot log hours (no assignment) is not offered.
		var foreign = await ProjectAsync(_api, null);
		var notAllowed = await WorkItemAsync(_api, foreign.Id, me.Person.Id);
		Assert.DoesNotContain((await me.Client.GetFromJsonAsync<PagedResult<MyTaskDto>>("/api/boards/my-tasks"))!.Items, t => t.Id == notAllowed.Id);

		var options = (await me.Client.GetFromJsonAsync<EntryOptionsDto>("/api/horas/options"))!;
		Assert.Contains(options.Projects, p => p.Id == project.Id);
		Assert.Contains(options.Activities, a => a.Name == "Reunión" && a.RequiresComment);
	}

	[Fact]
	public async Task Timer_turns_into_an_entry_rounded_to_a_quarter()
	{
		var me = await MemberAsync(_api);
		var project = await ProjectAsync(_api, null, me.Person.Id);
		var start = await me.Client.PostAsJsonAsync("/api/horas/timer/start", new StartTimerRequest { ProjectId = project.Id, Comment = "Soporte" });
		Assert.True(start.IsSuccessStatusCode, await start.Content.ReadAsStringAsync());
		await Problemas.AssertProblemaAsync(await me.Client.PostAsJsonAsync("/api/horas/timer/start", new StartTimerRequest { ProjectId = project.Id }), HttpStatusCode.Conflict, ErrorCodes.Timesheets.TimerRunning);

		var now = _api.Clock.GetUtcNow();
		try
		{
			// 40 minutes running, 30 paused (not counted), 10 more running: 50 minutes = 0.75 h.
			_api.Clock.Advance(TimeSpan.FromMinutes(40));
			Assert.True((await me.Client.PostAsync("/api/horas/timer/pause", null)).IsSuccessStatusCode);
			_api.Clock.Advance(TimeSpan.FromMinutes(30));
			var paused = (await me.Client.GetFromJsonAsync<TimerStateDto>("/api/horas/timer"))!.Timer!;
			Assert.True(paused.IsPaused);
			Assert.Equal(2400, paused.ElapsedSeconds);
			Assert.True((await me.Client.PostAsync("/api/horas/timer/resume", null)).IsSuccessStatusCode);
			_api.Clock.Advance(TimeSpan.FromMinutes(10));
			var stop = await me.Client.PostAsJsonAsync("/api/horas/timer/stop", new StopTimerRequest());
			Assert.True(stop.IsSuccessStatusCode, await stop.Content.ReadAsStringAsync());
			var result = (await stop.Content.ReadFromJsonAsync<StopTimerResponse>())!;
			Assert.Equal(0.75m, result.HoursAdded);

			var entry = await _api.WithDbAsync(db => db.Set<TimeEntry>().SingleAsync(e => e.PersonId == me.Person.Id));
			Assert.Equal(0.75m, entry.Hours);
			Assert.Equal("Soporte", entry.Comment);
			Assert.Null((await me.Client.GetFromJsonAsync<TimerStateDto>("/api/horas/timer"))!.Timer);
		}
		finally
		{
			_api.Clock.Set(now);
		}
	}

	[Fact]
	public async Task Month_calendar_and_home_summary()
	{
		var me = await MemberAsync(_api);
		var project = await ProjectAsync(_api, null, me.Person.Id);
		var monday = LastMonday(_api);
		await SaveOkAsync(me.Client, project.Id, monday, 5m);

		var month = (await me.Client.GetFromJsonAsync<MonthCalendarDto>($"/api/horas/month?year={monday.Year}&month={monday.Month}"))!;
		Assert.Equal(DateTime.DaysInMonth(monday.Year, monday.Month), month.Days.Count);
		Assert.Equal(5m, month.Days.Single(d => d.Date == monday).LoggedHours);
		Assert.Equal(TimesheetStates.Draft, month.Days.Single(d => d.Date == monday).WeekStatus);

		var summary = (await me.Client.GetFromJsonAsync<MyWeekSummaryDto>("/api/horas/home/my-week"))!;
		Assert.Equal(monday.AddDays(7), summary.WeekStart);
		Assert.Equal(monday, summary.PendingPreviousWeek);
	}

	[Fact]
	public async Task Without_hours_permission_cannot_load()
	{
		var user = await _api.WithDbAsync(db => TestData.UserAsync(db, roles: Quorum.Contracts.Seguridad.QuorumPermissions.Roles.Colaborador));
		await _api.WithDbAsync(async db =>
		{
			var role = new Quorum.Model.Seguridad.Role { Name = TestData.Unique("SoloMuro") };
			role.Permissions.Add(new Quorum.Model.Seguridad.RolePermission { Permission = Quorum.Contracts.Seguridad.QuorumPermissions.Muro.Publicar });
			db.Add(role);
			var tracked = await db.Set<Quorum.Model.Seguridad.User>().Include(u => u.UserRoles).FirstAsync(u => u.Id == user.Id);
			tracked.UserRoles.Clear();
			tracked.UserRoles.Add(new Quorum.Model.Seguridad.UserRole { RoleId = role.Id });
			await db.SaveChangesAsync();
		});
		var (client, _) = await _api.LoginAsync(user.UserName, TestData.DefaultPassword);
		var response = await SaveAsync(client, Guid.NewGuid(), LastMonday(_api), 1m);
		Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
	}
}
