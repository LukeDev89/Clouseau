using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Quorum.Contracts.TimeTracking;
using Quorum.Contracts.Security;
using Quorum.Model.People;
using Quorum.Model.Projects;
using Quorum.Model.Security;
using Quorum.Model.Boards;
using Quorum.Services.TimeTracking;
using Quorum.Testing;

namespace Quorum.IntegrationTests.TimeTracking;

/// <summary>Common setup of the hours tests: people with users, projects and dates relative to the test clock.</summary>
internal static class HoursTestKit
{
	public const string Timezone = "America/Argentina/Buenos_Aires";

	public static DateOnly Today(QuorumApiFactory api) => HoursRules.LocalToday(api.Clock.GetUtcNow(), Timezone);

	/// <summary>A past week without holidays (20 to 26 July 2026).</summary>
	public static readonly DateOnly KnownMonday = new(2026, 7, 20);

	/// <summary>Monday of last week: always in the past and editable.</summary>
	public static DateOnly LastMonday(QuorumApiFactory api) => HoursRules.WeekStartOf(Today(api)).AddDays(-7);

	public sealed record Member(Person Person, User User, HttpClient Client);

	public static async Task<Member> MemberAsync(QuorumApiFactory api, Guid? managerId = null, string role = QuorumPermissions.Roles.Collaborator)
	{
		var (person, user) = await api.WithDbAsync(db => TestData.PersonWithUserAsync(db, managerId, role));
		var (client, _) = await api.LoginAsync(user.UserName, TestData.DefaultPassword);
		return new Member(person, user, client);
	}

	public static Task<Project> ProjectAsync(QuorumApiFactory api, Guid? managerId, params Guid[] assigned) =>
		api.WithDbAsync(db => TestData.ProjectAsync(db, managerId, assigned));

	public static Task<Project> InternalProjectAsync(QuorumApiFactory api) => api.WithDbAsync(async db =>
	{
		var project = await TestData.ProjectAsync(db);
		project.IsInternal = true;
		project.IsBillable = false;
		await db.SaveChangesAsync();
		return project;
	});

	public static Task<WorkItem> WorkItemAsync(QuorumApiFactory api, Guid projectId, Guid? assignee, bool inSprint = true, WorkItemSource source = WorkItemSource.Jira) =>
		api.WithDbAsync(async db =>
		{
			var today = Today(api);
			var item = new WorkItem
			{
				ProjectId = projectId,
				Source = source,
				ExternalId = Guid.NewGuid().ToString("N")[..8],
				ExternalKey = TestData.Unique("QR").ToUpperInvariant(),
				Title = TestData.Unique("Tarea"),
				StateCategory = StateCategory.InProgress,
				AssigneePersonId = assignee,
				SprintName = inSprint ? "Sprint 1" : null,
				SprintStart = inSprint ? today.AddDays(-5) : null,
				SprintEnd = inSprint ? today.AddDays(5) : null,
			};
			db.Add(item);
			await db.SaveChangesAsync();
			return item;
		});

	public static Task<Guid> ActivityAsync(QuorumApiFactory api, string name) =>
		api.WithDbAsync(db => db.Set<ActivityType>().Where(a => a.Name == name).Select(a => a.Id).FirstAsync());

	public static Task<HttpResponseMessage> SaveAsync(HttpClient client, Guid projectId, DateOnly date, decimal hours, Guid? workItemId = null, Guid? activityId = null, string? comment = null) =>
		client.PutAsJsonAsync("/api/hours/cells", new SaveCellRequest { ProjectId = projectId, Date = date, Hours = hours, WorkItemId = workItemId, ActivityTypeId = activityId, Comment = comment });

	public static async Task SaveOkAsync(HttpClient client, Guid projectId, DateOnly date, decimal hours, Guid? workItemId = null, Guid? activityId = null, string? comment = null)
	{
		var response = await SaveAsync(client, projectId, date, hours, workItemId, activityId, comment);
		Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
	}

	public static async Task<WeekGridDto> WeekAsync(HttpClient client, DateOnly weekStart, Guid? personId = null) =>
		(await client.GetFromJsonAsync<WeekGridDto>($"/api/hours/week?weekStart={weekStart:yyyy-MM-dd}" + (personId is null ? string.Empty : $"&personId={personId}")))!;

	public static async Task SubmitAsync(HttpClient client, DateOnly weekStart)
	{
		var response = await client.PostAsJsonAsync("/api/hours/week/submit", new WeekRequest { WeekStart = weekStart });
		Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
	}
}
