using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Quorum.Contracts.Common;
using Quorum.Contracts.Errors;
using Quorum.Contracts.TimeTracking;
using Quorum.Contracts.Security;
using Quorum.IntegrationTests.Infrastructure;
using Quorum.Model.Communication;
using Quorum.Testing;
using static Quorum.IntegrationTests.TimeTracking.HoursTestKit;

namespace Quorum.IntegrationTests.TimeTracking;

[Collection(ApiCollection.Name)]
public class TimesheetApprovalTests(ApiFixture fixture)
{
	private readonly QuorumApiFactory _api = fixture.Api;

	private async Task<(Member Manager, Member Collaborator, DateOnly Monday, Guid TimesheetId)> SubmittedWeekAsync()
	{
		var manager = await MemberAsync(_api, role: QuorumPermissions.Roles.ProjectManager);
		var collaborator = await MemberAsync(_api, manager.Person.Id);
		var project = await ProjectAsync(_api, manager.Person.Id, collaborator.Person.Id);
		var monday = LastMonday(_api);
		await SaveOkAsync(collaborator.Client, project.Id, monday, 8m);
		await SubmitAsync(collaborator.Client, monday);
		var id = (await WeekAsync(collaborator.Client, monday)).TimesheetId!.Value;
		return (manager, collaborator, monday, id);
	}

	[Fact]
	public async Task Manager_approves_and_the_collaborator_is_notified()
	{
		var (manager, collaborator, monday, id) = await SubmittedWeekAsync();

		// The manager was told there is a week to approve.
		Assert.True(await _api.WithDbAsync(db => db.Set<Notification>().AnyAsync(n => n.UserId == manager.User.Id && n.Kind == "hours.weekSubmitted")));

		var list = (await manager.Client.GetFromJsonAsync<PagedResult<TimesheetSummaryDto>>("/api/hours/timesheets?status=Submitted"))!;
		var item = Assert.Single(list.Items);
		Assert.Equal(id, item.Id);
		Assert.Equal(8m, item.TotalHours);

		var pending = (await manager.Client.GetFromJsonAsync<PendingApprovalsDto>("/api/hours/home/pending-approvals"))!;
		Assert.Equal(1, pending.Count);

		var detail = (await manager.Client.GetFromJsonAsync<WeekGridDto>($"/api/hours/timesheets/{id}"))!;
		Assert.False(detail.CanEdit);
		Assert.Equal(8m, detail.TotalHours);

		var approve = await manager.Client.PostAsync($"/api/hours/timesheets/{id}/approve", null);
		Assert.True(approve.IsSuccessStatusCode, await approve.Content.ReadAsStringAsync());
		var week = await WeekAsync(collaborator.Client, monday);
		Assert.Equal(TimesheetStates.Approved, week.Status);
		Assert.NotNull(week.DecidedByName);
		Assert.True(await _api.WithDbAsync(db => db.Set<Notification>().AnyAsync(n => n.UserId == collaborator.User.Id && n.Kind == "hours.weekApproved")));

		// Approved and locked by default.
		await Problems.AssertProblemAsync(await SaveAsync(collaborator.Client, week.Rows[0].ProjectId, monday, 4m), HttpStatusCode.Conflict, ErrorCodes.Timesheets.WeekLocked);
		await Problems.AssertProblemAsync(await manager.Client.PostAsync($"/api/hours/timesheets/{id}/approve", null), HttpStatusCode.Conflict, ErrorCodes.Timesheets.InvalidStatus);
	}

	[Fact]
	public async Task Rejection_needs_a_reason_and_reopens_the_week()
	{
		var (manager, collaborator, monday, id) = await SubmittedWeekAsync();
		await Problems.AssertProblemAsync(
			await manager.Client.PostAsJsonAsync($"/api/hours/timesheets/{id}/reject", new RejectTimesheetRequest { Reason = " " }), HttpStatusCode.BadRequest, ErrorCodes.Validation);

		var reject = await manager.Client.PostAsJsonAsync($"/api/hours/timesheets/{id}/reject", new RejectTimesheetRequest { Reason = "Falta el detalle del jueves" });
		Assert.True(reject.IsSuccessStatusCode);
		var week = await WeekAsync(collaborator.Client, monday);
		Assert.Equal(TimesheetStates.Rejected, week.Status);
		Assert.Equal("Falta el detalle del jueves", week.RejectionReason);
		Assert.True(week.CanEdit);
		var notification = await _api.WithDbAsync(db => db.Set<Notification>().FirstAsync(n => n.UserId == collaborator.User.Id && n.Kind == "hours.weekRejected"));
		Assert.Equal("Falta el detalle del jueves", notification.Body);

		await SaveOkAsync(collaborator.Client, week.Rows[0].ProjectId, monday.AddDays(1), 8m);
		await SubmitAsync(collaborator.Client, monday);
		Assert.Equal(TimesheetStates.Submitted, (await WeekAsync(collaborator.Client, monday)).Status);
	}

	[Fact]
	public async Task Only_the_people_of_the_manager()
	{
		var (_, collaborator, monday, id) = await SubmittedWeekAsync();
		var otherManager = await MemberAsync(_api, role: QuorumPermissions.Roles.ProjectManager);

		var list = (await otherManager.Client.GetFromJsonAsync<PagedResult<TimesheetSummaryDto>>("/api/hours/timesheets"))!;
		Assert.DoesNotContain(list.Items, t => t.Id == id);
		Assert.Equal(HttpStatusCode.NotFound, (await otherManager.Client.GetAsync($"/api/hours/timesheets/{id}")).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await otherManager.Client.PostAsync($"/api/hours/timesheets/{id}/approve", null)).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await otherManager.Client.GetAsync($"/api/hours/week?weekStart={monday:yyyy-MM-dd}&personId={collaborator.Person.Id}")).StatusCode);

		// A collaborator has no approvals at all, and cannot approve themselves.
		Assert.Equal(HttpStatusCode.Forbidden, (await collaborator.Client.GetAsync("/api/hours/timesheets")).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await collaborator.Client.PostAsync($"/api/hours/timesheets/{id}/approve", null)).StatusCode);
		Assert.Equal(0, (await collaborator.Client.GetFromJsonAsync<PendingApprovalsDto>("/api/hours/home/pending-approvals"))!.Count);
	}

	[Fact]
	public async Task Manager_sees_the_week_of_their_people()
	{
		var (manager, collaborator, monday, _) = await SubmittedWeekAsync();
		var week = await WeekAsync(manager.Client, monday, collaborator.Person.Id);
		Assert.Equal(collaborator.Person.Id, week.PersonId);
		Assert.False(week.CanEdit);
	}

	[Fact]
	public async Task Batch_approval_reports_each_failure()
	{
		var (manager, collaborator, monday, first) = await SubmittedWeekAsync();
		var project = (await WeekAsync(collaborator.Client, monday)).Rows[0].ProjectId;
		var previous = monday.AddDays(-7);
		await SaveOkAsync(collaborator.Client, project, previous, 4m);
		await SubmitAsync(collaborator.Client, previous);
		var second = (await WeekAsync(collaborator.Client, previous)).TimesheetId!.Value;
		var draftWeek = monday.AddDays(-14);
		await SaveOkAsync(collaborator.Client, project, draftWeek, 1m);
		var draft = (await WeekAsync(collaborator.Client, draftWeek)).TimesheetId!.Value;

		var response = await manager.Client.PostAsJsonAsync("/api/hours/timesheets/approve", new BatchDecisionRequest { Ids = [first, second, draft] });
		var result = (await response.Content.ReadFromJsonAsync<BatchDecisionResult>())!;
		Assert.Equal(2, result.Processed);
		Assert.Equal(ErrorCodes.Timesheets.InvalidStatus, Assert.Single(result.Errors).Code);

		await Problems.AssertProblemAsync(
			await manager.Client.PostAsJsonAsync("/api/hours/timesheets/reject", new BatchDecisionRequest { Ids = [draft] }), HttpStatusCode.BadRequest, ErrorCodes.Timesheets.ReasonRequired);
	}
}
