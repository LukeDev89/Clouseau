using System.Net;
using System.Net.Http.Json;
using Quorum.Contracts.Common;
using Quorum.Contracts.Errors;
using Quorum.Contracts.Security;
using Quorum.Contracts.Boards;
using Quorum.IntegrationTests.Infrastructure;
using Quorum.Model.TimeTracking;
using Quorum.Model.Projects;
using Quorum.Testing;

namespace Quorum.IntegrationTests.Boards;

[Collection(ApiCollection.Name)]
public class ActivityTypesAndTasksTests(ApiFixture fixture)
{
	private readonly QuorumApiFactory _api = fixture.Api;

	[Fact]
	public async Task Activity_types_are_managed_with_system_configuration_and_read_by_everyone()
	{
		var admin = await _api.AdminAsync();
		var name = TestData.Unique("Actividad");
		var created = await admin.PostAsJsonAsync("/api/boards/activity-types", new SaveActivityTypeRequest { Name = name, RequiresComment = true, Color = "#2563eb" });
		Assert.Equal(HttpStatusCode.OK, created.StatusCode);
		var type = (await created.Content.ReadFromJsonAsync<ActivityTypeDto>())!;
		Assert.True(type.RequiresComment);

		await Problems.AssertProblemAsync(await admin.PostAsJsonAsync("/api/boards/activity-types", new SaveActivityTypeRequest { Name = name.ToUpperInvariant() }),
			HttpStatusCode.Conflict, ErrorCodes.Boards.ActivityTypeNameTaken);
		await Problems.AssertProblemAsync(await admin.PostAsJsonAsync("/api/boards/activity-types", new SaveActivityTypeRequest { Name = "x", Color = "rojo" }),
			HttpStatusCode.BadRequest, ErrorCodes.Validation);

		// The seed ones are there; a collaborator reads the active ones and cannot edit.
		var (_, user) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db));
		var (collaborator, _) = await _api.LoginAsync(user.UserName, TestData.DefaultPassword);
		var visible = (await collaborator.GetFromJsonAsync<List<ActivityTypeDto>>("/api/boards/activity-types"))!;
		Assert.Contains(visible, a => a.Name == "Reunión" && a.RequiresComment);
		Assert.Contains(visible, a => a.Id == type.Id);
		Assert.Equal(HttpStatusCode.Forbidden, (await collaborator.PostAsJsonAsync("/api/boards/activity-types", new SaveActivityTypeRequest { Name = "Otra" })).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await collaborator.DeleteAsync($"/api/boards/activity-types/{type.Id}")).StatusCode);

		// Deactivated: out of the default list. With hours it cannot be deleted.
		var off = await admin.PutAsJsonAsync($"/api/boards/activity-types/{type.Id}", new SaveActivityTypeRequest { Name = name, IsActive = false });
		Assert.Equal(HttpStatusCode.OK, off.StatusCode);
		Assert.DoesNotContain((await collaborator.GetFromJsonAsync<List<ActivityTypeDto>>("/api/boards/activity-types"))!, a => a.Id == type.Id);
		Assert.Contains((await admin.GetFromJsonAsync<List<ActivityTypeDto>>("/api/boards/activity-types?includeInactive=true"))!, a => a.Id == type.Id);

		var person = await _api.WithDbAsync(db => TestData.PersonAsync(db));
		var project = await _api.WithDbAsync(db => TestData.ProjectAsync(db, null, person.Id));
		await _api.WithDbAsync(async db =>
		{
			db.Add(new TimeEntry
			{
				Timesheet = new Timesheet { PersonId = person.Id, WeekStart = new DateOnly(2026, 12, 7) },
				PersonId = person.Id, Date = new DateOnly(2026, 12, 7), ProjectId = project.Id, ActivityTypeId = type.Id, Hours = 1m,
			});
			await db.SaveChangesAsync();
		});
		await Problems.AssertProblemAsync(await admin.DeleteAsync($"/api/boards/activity-types/{type.Id}"), HttpStatusCode.Conflict, ErrorCodes.Boards.ActivityTypeInUse);

		var unused = (await (await admin.PostAsJsonAsync("/api/boards/activity-types", new SaveActivityTypeRequest { Name = TestData.Unique("Borrable") }))
			.Content.ReadFromJsonAsync<ActivityTypeDto>())!;
		Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/boards/activity-types/{unused.Id}")).StatusCode);
	}

	[Fact]
	public async Task Each_activity_type_counts_its_own_time_entries()
	{
		// The settings screen showed the counts moved between rows from one run to another: each type must count only its entries.
		var admin = await _api.AdminAsync();
		async Task<ActivityTypeDto> CreateAsync(string name) =>
			(await (await admin.PostAsJsonAsync("/api/boards/activity-types", new SaveActivityTypeRequest { Name = TestData.Unique(name) })).Content.ReadFromJsonAsync<ActivityTypeDto>())!;
		var few = await CreateAsync("Pocas");
		var many = await CreateAsync("Muchas");
		var person = await _api.WithDbAsync(db => TestData.PersonAsync(db));
		var project = await _api.WithDbAsync(db => TestData.ProjectAsync(db, null, person.Id));
		await _api.WithDbAsync(async db =>
		{
			var sheet = new Timesheet { PersonId = person.Id, WeekStart = new DateOnly(2026, 11, 30) };
			foreach (var (type, day) in new[] { (few.Id, 0), (many.Id, 1), (many.Id, 2), (many.Id, 3) })
				db.Add(new TimeEntry { Timesheet = sheet, PersonId = person.Id, Date = sheet.WeekStart.AddDays(day), ProjectId = project.Id, ActivityTypeId = type, Hours = 1m });
			await db.SaveChangesAsync();
		});

		var list = (await admin.GetFromJsonAsync<List<ActivityTypeDto>>("/api/boards/activity-types?includeInactive=true"))!;
		Assert.Equal(1, list.Single(a => a.Id == few.Id).EntryCount);
		Assert.Equal(3, list.Single(a => a.Id == many.Id).EntryCount);
	}

	[Fact]
	public async Task The_project_manager_manages_internal_tasks_and_the_team_sees_them_in_my_tasks()
	{
		var (manager, managerUser) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.ProjectManager));
		var (member, memberUser) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db));
		var (outsider, outsiderUser) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db));
		var (_, otherManagerUser) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.ProjectManager));
		var project = await _api.WithDbAsync(db => TestData.ProjectAsync(db, manager.Id, member.Id));
		var (managerClient, _) = await _api.LoginAsync(managerUser.UserName, TestData.DefaultPassword);

		var created = await managerClient.PostAsJsonAsync($"/api/boards/projects/{project.Id}/internal-tasks", new SaveInternalTaskRequest
		{
			Title = "Capacitación interna", Description = "Onboarding", StateCategory = StateCategories.InProgress, OriginalEstimateHours = 6m,
		});
		Assert.Equal(HttpStatusCode.OK, created.StatusCode);
		var task = (await created.Content.ReadFromJsonAsync<WorkItemDto>())!;
		Assert.Equal("Internal", task.Source);

		var assigned = (await (await managerClient.PostAsJsonAsync($"/api/boards/projects/{project.Id}/internal-tasks", new SaveInternalTaskRequest
		{
			Title = "Documentar API", AssigneePersonId = outsider.Id,
		})).Content.ReadFromJsonAsync<WorkItemDto>())!;
		Assert.Equal(outsider.Id, assigned.AssigneePersonId);

		var list = (await managerClient.GetFromJsonAsync<PagedResult<WorkItemDto>>($"/api/boards/projects/{project.Id}/internal-tasks?search=capacit"))!;
		Assert.Equal(task.Id, Assert.Single(list.Items).Id);

		// Another manager (not of this project: it does not exist for them) and a collaborator cannot.
		var (otherManager, _) = await _api.LoginAsync(otherManagerUser.UserName, TestData.DefaultPassword);
		Assert.Equal(HttpStatusCode.NotFound, (await otherManager.PostAsJsonAsync($"/api/boards/projects/{project.Id}/internal-tasks",
			new SaveInternalTaskRequest { Title = "No" })).StatusCode);
		var (memberClient, _) = await _api.LoginAsync(memberUser.UserName, TestData.DefaultPassword);
		Assert.Equal(HttpStatusCode.Forbidden, (await memberClient.GetAsync($"/api/boards/projects/{project.Id}/internal-tasks")).StatusCode);

		// The member sees the unassigned task of his project; the assigned one only its assignee.
		var memberTasks = (await memberClient.GetFromJsonAsync<PagedResult<MyTaskDto>>("/api/boards/my-tasks"))!;
		Assert.Contains(memberTasks.Items, t => t.Id == task.Id);
		Assert.DoesNotContain(memberTasks.Items, t => t.Id == assigned.Id);
		// "My tasks" only offers what the person can log hours on: the assignee sees it once assigned to the project.
		var (outsiderClient, _) = await _api.LoginAsync(outsiderUser.UserName, TestData.DefaultPassword);
		Assert.DoesNotContain((await outsiderClient.GetFromJsonAsync<PagedResult<MyTaskDto>>("/api/boards/my-tasks"))!.Items, t => t.Id == assigned.Id);
		await _api.WithDbAsync(async db =>
		{
			db.Add(new ProjectAssignment { ProjectId = project.Id, PersonId = outsider.Id, From = new DateOnly(2024, 1, 1), SoldAllocationPercent = 50, PlannedAllocationPercent = 50 });
			await db.SaveChangesAsync();
		});
		var outsiderTasks = (await outsiderClient.GetFromJsonAsync<PagedResult<MyTaskDto>>("/api/boards/my-tasks"))!;
		Assert.Contains(outsiderTasks.Items, t => t.Id == assigned.Id);
		Assert.Contains(outsiderTasks.Items, t => t.Id == task.Id); // now on the team: also the unassigned one

		// Done: out of "My tasks". Delete works without hours.
		var done = await managerClient.PutAsJsonAsync($"/api/boards/internal-tasks/{task.Id}", new SaveInternalTaskRequest { Title = "Capacitación interna", StateCategory = StateCategories.Done });
		Assert.NotNull((await done.Content.ReadFromJsonAsync<WorkItemDto>())!.ClosedAt);
		Assert.DoesNotContain((await memberClient.GetFromJsonAsync<PagedResult<MyTaskDto>>("/api/boards/my-tasks"))!.Items, t => t.Id == task.Id);
		Assert.Equal(HttpStatusCode.NoContent, (await managerClient.DeleteAsync($"/api/boards/internal-tasks/{task.Id}")).StatusCode);
	}

	[Fact]
	public async Task My_tasks_needs_the_permission_to_load_hours()
	{
		var user = await _api.WithDbAsync(db => TestData.UserAsync(db));
		var (client, _) = await _api.LoginAsync(user.UserName, TestData.DefaultPassword);
		Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/boards/my-tasks")).StatusCode);

		// Without person: empty.
		var admin = await _api.AdminAsync();
		Assert.Empty((await admin.GetFromJsonAsync<PagedResult<MyTaskDto>>("/api/boards/my-tasks"))!.Items);
	}
}
