using System.Net;
using Quorum.Contracts.Errors;
using Quorum.IntegrationTests.Infrastructure;

namespace Quorum.IntegrationTests.Security;

/// <summary>
/// The seed administrator is not a person: its personal calls (my week, my absences, my profile) answer the localized "no person" error,
/// never a 500, and the shared screens it uses (home, approvals, calendar, summaries) answer normally.
/// </summary>
[Collection(ApiCollection.Name)]
public class NoPersonUserTests(ApiFixture fixture)
{
	[Theory]
	[InlineData("/api/hours/home/my-week", HttpStatusCode.Conflict, ErrorCodes.Timesheets.NoPerson)]
	[InlineData("/api/hours/week?weekStart=2026-12-14", HttpStatusCode.Conflict, ErrorCodes.Timesheets.NoPerson)]
	[InlineData("/api/hours/month?year=2026&month=12", HttpStatusCode.Conflict, ErrorCodes.Timesheets.NoPerson)]
	[InlineData("/api/hours/timer", HttpStatusCode.Conflict, ErrorCodes.Timesheets.NoPerson)]
	[InlineData("/api/absences/me/balances", HttpStatusCode.BadRequest, ErrorCodes.Absences.NoPerson)]
	[InlineData("/api/absences/me/requests", HttpStatusCode.BadRequest, ErrorCodes.Absences.NoPerson)]
	[InlineData("/api/people/profile", HttpStatusCode.NotFound, ErrorCodes.People.NoLinkedPerson)]
	public async Task Personal_calls_answer_the_localized_no_person_error(string url, HttpStatusCode status, string code)
	{
		var admin = await fixture.Api.AdminAsync();
		using var request = new HttpRequestMessage(HttpMethod.Get, url);
		request.Headers.AcceptLanguage.ParseAdd("es-AR");
		var response = await admin.SendAsync(request);
		var (actualStatus, actualCode, body) = await Problems.ReadAsync(response);
		Assert.True(actualStatus == status, $"{url}: expected {(int)status} but got {(int)actualStatus}: {body}");
		Assert.Equal(code, actualCode);
		Assert.Contains("persona", body.GetProperty("detail").GetString(), StringComparison.OrdinalIgnoreCase);
	}

	[Theory]
	[InlineData("/api/absences/me/summary")]
	[InlineData("/api/absences/calendar?year=2026&month=12")]
	[InlineData("/api/hours/home/pending-approvals")]
	[InlineData("/api/boards/my-tasks")]
	[InlineData("/api/inventory/mine")]
	[InlineData("/api/inventory/summary")]
	[InlineData("/api/feedback/summary")]
	[InlineData("/api/incidents/summary")]
	public async Task Shared_calls_work_without_a_person(string url)
	{
		var admin = await fixture.Api.AdminAsync();
		var response = await admin.GetAsync(url);
		Assert.True(response.IsSuccessStatusCode, $"{url}: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
	}
}
