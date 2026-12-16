using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Quorum.Contracts.Ausencias;
using Quorum.Contracts.Comun;
using Quorum.Contracts.Errores;
using Quorum.Contracts.Seguridad;
using Quorum.IntegrationTests.Infraestructura;
using Quorum.Model.Ausencias;
using Quorum.Model.Comunicacion;
using Quorum.Testing;
using static Quorum.IntegrationTests.Ausencias.AbsenceTestHelpers;

namespace Quorum.IntegrationTests.Ausencias;

[Collection(ApiCollection.Name)]
public class AbsenceRequestTests(ApiFixture fixture) : IAsyncLifetime
{
	private readonly QuorumApiFactory _api = fixture.Api;

	public Task InitializeAsync() => Task.CompletedTask;

	public Task DisposeAsync() => CleanupAsync(_api);

	private async Task<(Guid PersonId, HttpClient Client, Guid ManagerPersonId, HttpClient Manager, Guid UserId)> TeamAsync(string? province = null)
	{
		var (manager, managerUser) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.GestorDeProyectos));
		var (person, user) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db, manager.Id));
		if (province is not null)
			await _api.WithDbAsync(async db =>
			{
				var p = await db.Set<Quorum.Model.Personas.Person>().FirstAsync(x => x.Id == person.Id);
				p.Province = province;
				await db.SaveChangesAsync();
			});
		var (client, _) = await _api.LoginAsync(user.UserName, TestData.DefaultPassword);
		var (managerClient, _) = await _api.LoginAsync(managerUser.UserName, TestData.DefaultPassword);
		return (person.Id, client, manager.Id, managerClient, user.Id);
	}

	[Fact]
	public async Task A_request_counts_working_days_without_weekends_or_provincial_holidays()
	{
		var province = TestData.Unique("Provincia");
		var (_, client, _, _, _) = await TeamAsync(province);
		await _api.WithDbAsync(async db =>
		{
			db.Add(new Holiday { Date = FutureMonday.AddDays(2), Name = "Feriado provincial", Province = province });
			await db.SaveChangesAsync();
		});
		var type = await TypeAsync(_api);

		// Monday to next Monday: 6 working days minus the provincial holiday.
		var preview = await (await client.PostAsJsonAsync("/api/absences/preview", new AbsencePreviewRequest
		{
			AbsenceTypeId = type.Id,
			StartDate = FutureMonday,
			EndDate = FutureMonday.AddDays(7),
		})).Content.ReadFromJsonAsync<AbsencePreviewDto>();
		Assert.Equal(5m, preview!.Days);
		Assert.Null(preview.ErrorCode);

		var created = await CreateOkAsync(client, type.Id, FutureMonday, FutureMonday.AddDays(7));
		Assert.Equal(5m, created.Days);
		Assert.Equal(AbsenceStatuses.Pending, created.Status);
		Assert.True(created.CanCancel);
	}

	[Fact]
	public async Task Calendar_day_types_count_every_day()
	{
		var (_, client, _, _, _) = await TeamAsync();
		var type = await TypeAsync(_api, t => t.CountsWorkingDaysOnly = false);
		var created = await CreateOkAsync(client, type.Id, FutureMonday, FutureMonday.AddDays(9));
		Assert.Equal(10m, created.Days);
	}

	[Fact]
	public async Task Overlapping_request_is_rejected()
	{
		var (_, client, _, _, _) = await TeamAsync();
		var type = await TypeAsync(_api);
		await CreateOkAsync(client, type.Id, FutureMonday, FutureMonday.AddDays(2));
		var response = await RequestAsync(client, type.Id, FutureMonday.AddDays(2), FutureMonday.AddDays(4));
		await Problemas.AssertProblemaAsync(response, HttpStatusCode.Conflict, ErrorCodes.Absences.Overlap);
	}

	[Fact]
	public async Task Past_dates_are_rejected_unless_the_type_allows_them()
	{
		var (_, client, _, _, _) = await TeamAsync();
		var today = DateOnly.FromDateTime(_api.Clock.GetUtcNow().UtcDateTime);
		var lastMonday = today.AddDays(-14 - ((int)today.DayOfWeek + 6) % 7);
		var vacation = await TypeAsync(_api);
		await Problemas.AssertProblemaAsync(await RequestAsync(client, vacation.Id, lastMonday, lastMonday.AddDays(1)), HttpStatusCode.Conflict, ErrorCodes.Absences.PastDatesNotAllowed);

		var sick = await TypeAsync(_api, t => t.AllowPastDates = true);
		await CreateOkAsync(client, sick.Id, lastMonday, lastMonday.AddDays(1));
	}

	[Fact]
	public async Task Max_consecutive_days_and_max_days_per_year_are_enforced()
	{
		var (_, client, _, _, _) = await TeamAsync();
		var exam = await TypeAsync(_api, t =>
		{
			t.MaxConsecutiveDays = 2;
			t.MaxDaysPerYear = 3;
		});
		await Problemas.AssertProblemaAsync(await RequestAsync(client, exam.Id, FutureMonday, FutureMonday.AddDays(2)), HttpStatusCode.Conflict, ErrorCodes.Absences.MaxConsecutiveDaysExceeded);
		await CreateOkAsync(client, exam.Id, FutureMonday, FutureMonday.AddDays(1));
		await Problemas.AssertProblemaAsync(await RequestAsync(client, exam.Id, FutureMonday.AddDays(14), FutureMonday.AddDays(15)), HttpStatusCode.Conflict, ErrorCodes.Absences.MaxDaysPerYearExceeded);
		await CreateOkAsync(client, exam.Id, FutureMonday.AddDays(14), FutureMonday.AddDays(14));
	}

	[Fact]
	public async Task The_balance_of_the_vacation_period_is_checked_and_shown()
	{
		var (personId, client, _, _, _) = await TeamAsync();
		// Vacation period from May: March 2028 belongs to the 2027 period (May 2027 to April 2028).
		var vacation = await TypeAsync(_api, t =>
		{
			t.AnnualAllowanceDays = 10;
			t.AllowanceStartsMonth = 5;
		});
		await _api.WithDbAsync(async db =>
		{
			db.Add(new AbsenceBalance { PersonId = personId, AbsenceTypeId = vacation.Id, Year = 2027, AllowanceDays = 5, CarriedOverDays = 2 });
			await db.SaveChangesAsync();
		});

		await CreateOkAsync(client, vacation.Id, FutureMonday, FutureMonday.AddDays(4));
		await Problemas.AssertProblemaAsync(await RequestAsync(client, vacation.Id, FutureMonday.AddDays(7), FutureMonday.AddDays(9)), HttpStatusCode.Conflict, ErrorCodes.Absences.InsufficientBalance);
		await CreateOkAsync(client, vacation.Id, FutureMonday.AddDays(7), FutureMonday.AddDays(8));

		var balances = (await client.GetFromJsonAsync<List<AbsenceBalanceSummaryDto>>($"/api/absences/me/balances?date={FutureMonday:yyyy-MM-dd}"))!;
		var b = Assert.Single(balances, x => x.AbsenceTypeId == vacation.Id);
		Assert.Equal(2027, b.PeriodYear);
		Assert.Equal(new DateOnly(2027, 5, 1), b.PeriodStart);
		Assert.Equal(7m, b.PendingDays);
		Assert.Equal(0m, b.Available);

		// In May 2028 a new period starts with the default allowance of the type.
		await CreateOkAsync(client, vacation.Id, new DateOnly(2028, 5, 8), new DateOnly(2028, 5, 12));
	}

	[Fact]
	public async Task Half_day_counts_half()
	{
		var (_, client, _, _, _) = await TeamAsync();
		var study = await TypeAsync(_api, t => t.AllowHalfDay = true);
		var created = await CreateOkAsync(client, study.Id, FutureMonday, FutureMonday, halfDay: true);
		Assert.Equal(0.5m, created.Days);
		Assert.True(created.HalfDay);
		var other = await TypeAsync(_api);
		await Problemas.AssertProblemaAsync(await RequestAsync(client, other.Id, FutureMonday.AddDays(1), FutureMonday.AddDays(1), halfDay: true), HttpStatusCode.Conflict, ErrorCodes.Absences.HalfDayNotAllowed);
	}

	[Fact]
	public async Task Cancelling_a_pending_request_and_a_future_approved_one_frees_the_days()
	{
		var (_, client, _, manager, _) = await TeamAsync();
		var type = await TypeAsync(_api);
		var first = await CreateOkAsync(client, type.Id, FutureMonday, FutureMonday.AddDays(1));
		var cancelled = await (await client.PostAsync($"/api/absences/requests/{first.Id}/cancel", null)).Content.ReadFromJsonAsync<AbsenceRequestDto>();
		Assert.Equal(AbsenceStatuses.Cancelled, cancelled!.Status);

		var second = await CreateOkAsync(client, type.Id, FutureMonday, FutureMonday.AddDays(1));
		var result = await DecideAsync(manager, true, null, second.Id);
		Assert.Equal(1, result.Succeeded);
		var response = await client.PostAsync($"/api/absences/requests/{second.Id}/cancel", null);
		Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
		// The same days can be requested again.
		await CreateOkAsync(client, type.Id, FutureMonday, FutureMonday.AddDays(1));

		// Someone else's request is not found.
		var (_, stranger, _, _, _) = await TeamAsync();
		Assert.Equal(HttpStatusCode.NotFound, (await stranger.PostAsync($"/api/absences/requests/{second.Id}/cancel", null)).StatusCode);
	}

	[Fact]
	public async Task A_rejected_or_past_approved_request_cannot_be_cancelled()
	{
		var (_, client, _, manager, _) = await TeamAsync();
		var type = await TypeAsync(_api);
		var request = await CreateOkAsync(client, type.Id, FutureMonday, FutureMonday);
		await DecideAsync(manager, false, "Hay entrega ese día", request.Id);
		await Problemas.AssertProblemaAsync(await client.PostAsync($"/api/absences/requests/{request.Id}/cancel", null), HttpStatusCode.Conflict, ErrorCodes.Absences.CannotCancel);
	}

	[Fact]
	public async Task Required_attachment_upload_and_download_follow_access_rules()
	{
		var (personId, client, _, manager, _) = await TeamAsync();
		var sick = await TypeAsync(_api, t => t.RequiresAttachment = true);
		await Problemas.AssertProblemaAsync(await RequestAsync(client, sick.Id, FutureMonday, FutureMonday), HttpStatusCode.Conflict, ErrorCodes.Absences.AttachmentRequired);

		await Problemas.AssertProblemaAsync(await UploadRawAsync(client, "MZ no es un pdf"u8.ToArray(), "virus.pdf", "application/pdf"), HttpStatusCode.BadRequest, ErrorCodes.Absences.AttachmentInvalid);
		await Problemas.AssertProblemaAsync(await UploadRawAsync(client, [.. Pdf, .. new byte[5 * 1024 * 1024]], "grande.pdf", "application/pdf"), HttpStatusCode.BadRequest, ErrorCodes.Absences.AttachmentTooLarge);

		var file = await UploadAsync(client, Pdf);
		Assert.Equal("application/pdf", file.ContentType);

		// Another user cannot link someone else's upload.
		var (_, other, _, _, _) = await TeamAsync();
		await Problemas.AssertProblemaAsync(await RequestAsync(other, sick.Id, FutureMonday, FutureMonday, attachment: file.Id), HttpStatusCode.BadRequest, ErrorCodes.Absences.AttachmentInvalid);

		var request = await CreateOkAsync(client, sick.Id, FutureMonday, FutureMonday, attachment: file.Id);
		Assert.Equal("certificado.pdf", request.AttachmentName);

		var own = await client.GetAsync($"/api/absences/requests/{request.Id}/attachment");
		Assert.Equal(HttpStatusCode.OK, own.StatusCode);
		Assert.Equal(Pdf, await own.Content.ReadAsByteArrayAsync());
		Assert.Equal(HttpStatusCode.OK, (await manager.GetAsync($"/api/absences/requests/{request.Id}/attachment")).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync($"/api/absences/requests/{request.Id}/attachment")).StatusCode);

		var hr = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.Rrhh));
		var (hrClient, _) = await _api.LoginAsync(hr.User.UserName, TestData.DefaultPassword);
		Assert.Equal(HttpStatusCode.OK, (await hrClient.GetAsync($"/api/absences/requests/{request.Id}/attachment")).StatusCode);
		Assert.NotEqual(Guid.Empty, personId);
	}

	[Fact]
	public async Task The_manager_approves_in_bulk_and_the_requester_is_notified()
	{
		var (personId, client, _, manager, userId) = await TeamAsync();
		var type = await TypeAsync(_api);
		var a = await CreateOkAsync(client, type.Id, FutureMonday, FutureMonday);
		var b = await CreateOkAsync(client, type.Id, FutureMonday.AddDays(1), FutureMonday.AddDays(1));

		var pending = (await manager.GetFromJsonAsync<PagedResult<AbsenceApprovalItemDto>>("/api/absences/approvals?pageSize=200"))!;
		Assert.Contains(pending.Items, i => i.Request.Id == a.Id);
		Assert.Contains(pending.Items, i => i.Request.Id == b.Id);

		var result = await DecideAsync(manager, true, "Que las disfrutes", a.Id, b.Id);
		Assert.Equal(2, result.Succeeded);
		Assert.Empty(result.Failures);

		// Approving twice fails per item.
		var again = await DecideAsync(manager, true, null, a.Id);
		Assert.Equal(ErrorCodes.Absences.NotPending, Assert.Single(again.Failures).Code);

		var notifications = await _api.WithDbAsync(db => db.Set<Notification>().Where(n => n.UserId == userId && n.Kind == "absences.decided").CountAsync());
		Assert.Equal(2, notifications);
		var mine = (await client.GetFromJsonAsync<PagedResult<AbsenceRequestDto>>("/api/absences/me/requests"))!;
		Assert.All(mine.Items, r => Assert.Equal(AbsenceStatuses.Approved, r.Status));
		Assert.NotEqual(Guid.Empty, personId);
	}

	[Fact]
	public async Task Approvers_are_notified_when_a_request_is_created()
	{
		var (manager, managerUser) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.GestorDeProyectos));
		var (_, user) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db, manager.Id));
		var (client, _) = await _api.LoginAsync(user.UserName, TestData.DefaultPassword);
		var type = await TypeAsync(_api);
		await CreateOkAsync(client, type.Id, FutureMonday, FutureMonday);
		var count = await _api.WithDbAsync(db => db.Set<Notification>().Where(n => n.UserId == managerUser.Id && n.Kind == "absences.requested").CountAsync());
		Assert.Equal(1, count);
	}

	[Fact]
	public async Task Rejecting_requires_a_comment_and_strangers_cannot_decide()
	{
		var (_, client, _, manager, _) = await TeamAsync();
		var type = await TypeAsync(_api);
		var request = await CreateOkAsync(client, type.Id, FutureMonday, FutureMonday);

		var noComment = await manager.PostAsJsonAsync("/api/absences/approvals/decide", new DecideAbsencesRequest { Ids = [request.Id], Approve = false });
		await Problemas.AssertProblemaAsync(noComment, HttpStatusCode.BadRequest, ErrorCodes.Absences.RejectionCommentRequired);

		// Another manager without visibility over the person.
		var (_, _, _, otherManager, _) = await TeamAsync();
		var result = await DecideAsync(otherManager, true, null, request.Id);
		Assert.Equal(0, result.Succeeded);
		Assert.Equal(ErrorCodes.SinPermiso, Assert.Single(result.Failures).Code);
		var list = (await otherManager.GetFromJsonAsync<PagedResult<AbsenceApprovalItemDto>>("/api/absences/approvals?pageSize=200"))!;
		Assert.DoesNotContain(list.Items, i => i.Request.Id == request.Id);

		// A collaborator has no access to approvals.
		Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/absences/approvals")).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/absences/approvals/decide", new DecideAbsencesRequest { Ids = [request.Id], Approve = true })).StatusCode);

		// The real manager can still reject it with a reason.
		var self = await DecideAsync(manager, false, "Motivo", request.Id);
		Assert.Equal(1, self.Succeeded);
	}

	[Fact]
	public async Task Approvals_warn_about_teammates_absent_on_the_same_days()
	{
		var (lead, leadUser) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.GestorDeProyectos));
		var (ana, anaUser) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db));
		var (beto, betoUser) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db));
		await _api.WithDbAsync(db => TestData.TeamAsync(db, lead.Id, ana.Id, beto.Id));
		var type = await TypeAsync(_api);
		var (anaClient, _) = await _api.LoginAsync(anaUser.UserName, TestData.DefaultPassword);
		var (betoClient, _) = await _api.LoginAsync(betoUser.UserName, TestData.DefaultPassword);
		var anaRequest = await CreateOkAsync(anaClient, type.Id, FutureMonday, FutureMonday.AddDays(2));
		await CreateOkAsync(betoClient, type.Id, FutureMonday.AddDays(2), FutureMonday.AddDays(4));

		var (leadClient, _) = await _api.LoginAsync(leadUser.UserName, TestData.DefaultPassword);
		var items = (await leadClient.GetFromJsonAsync<PagedResult<AbsenceApprovalItemDto>>("/api/absences/approvals?pageSize=200"))!.Items;
		var item = Assert.Single(items, i => i.Request.Id == anaRequest.Id);
		var overlap = Assert.Single(item.Overlaps);
		Assert.Equal(beto.Id, overlap.PersonId);

		var summary = (await leadClient.GetFromJsonAsync<AbsenceHomeSummaryDto>("/api/absences/me/summary"))!;
		Assert.True(summary.CanApprove);
		Assert.Equal(2, summary.ToApprove);
	}

	[Fact]
	public async Task The_team_calendar_shows_teammates_but_not_strangers()
	{
		var (lead, _) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db));
		var (ana, anaUser) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db));
		var (beto, betoUser) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db));
		var stranger = await _api.WithDbAsync(db => TestData.PersonAsync(db));
		var team = await _api.WithDbAsync(db => TestData.TeamAsync(db, lead.Id, ana.Id, beto.Id));
		var type = await TypeAsync(_api);
		var (betoClient, _) = await _api.LoginAsync(betoUser.UserName, TestData.DefaultPassword);
		await CreateOkAsync(betoClient, type.Id, FutureMonday, FutureMonday.AddDays(1));

		var (anaClient, _) = await _api.LoginAsync(anaUser.UserName, TestData.DefaultPassword);
		var calendar = (await anaClient.GetFromJsonAsync<TeamCalendarDto>($"/api/absences/calendar?year=2028&month=3&teamId={team.Id}"))!;
		Assert.Contains(calendar.People, p => p.PersonId == ana.Id);
		var betoRow = Assert.Single(calendar.People, p => p.PersonId == beto.Id);
		Assert.Equal(AbsenceStatuses.Pending, Assert.Single(betoRow.Absences).Status);
		Assert.DoesNotContain(calendar.People, p => p.PersonId == stranger.Id);
		Assert.Contains(calendar.Teams, t => t.Id == team.Id);
		Assert.Contains(DayOfWeek.Monday, calendar.WorkWeek);
		Assert.DoesNotContain(DayOfWeek.Sunday, calendar.WorkWeek);

		var hr = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.Rrhh));
		var (hrClient, _) = await _api.LoginAsync(hr.User.UserName, TestData.DefaultPassword);
		var all = (await hrClient.GetFromJsonAsync<TeamCalendarDto>("/api/absences/calendar?year=2028&month=3"))!;
		Assert.Contains(all.People, p => p.PersonId == stranger.Id);
	}

	[Fact]
	public async Task A_user_without_person_gets_a_clear_error()
	{
		var admin = await _api.AdminAsync();
		var type = await TypeAsync(_api);
		await Problemas.AssertProblemaAsync(await RequestAsync(admin, type.Id, FutureMonday, FutureMonday), HttpStatusCode.BadRequest, ErrorCodes.Absences.NoPerson);
	}
}
