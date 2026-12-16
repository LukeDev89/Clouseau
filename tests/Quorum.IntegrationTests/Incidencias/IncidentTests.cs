using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Quorum.Contracts.Comun;
using Quorum.Contracts.Errores;
using Quorum.Contracts.Incidencias;
using Quorum.Contracts.Seguridad;
using Quorum.IntegrationTests.Feedback;
using Quorum.IntegrationTests.Infraestructura;
using Quorum.Model.Comunicacion;
using Quorum.Testing;

namespace Quorum.IntegrationTests.Incidencias;

[Collection(ApiCollection.Name)]
public class IncidentTests(ApiFixture fixture)
{
	private readonly QuorumApiFactory _api = fixture.Api;

	private static SaveIncidentRequest Request(Guid subject, bool confidential, IncidentSeverityLevel severity = IncidentSeverityLevel.Medium) => new()
	{
		SubjectPersonId = subject,
		Title = TestData.Unique("Incidencia"),
		Description = "Llegó tarde a la reunión con el cliente.",
		Category = "Conducta",
		Severity = severity,
		OccurredOn = new DateOnly(2026, 3, 10),
		IsConfidential = confidential,
	};

	private async Task<HttpClient> LoginAsync(string userName) => (await _api.LoginAsync(userName, TestData.DefaultPassword)).Client;

	[Fact]
	public async Task Confidential_incident_is_hidden_from_managers()
	{
		var (manager, managerUser) = await _api.WithDbAsync(db =>
			TestData.PersonWithUserAsync(db, null, QuorumPermissions.Roles.Colaborador, QuorumPermissions.Roles.GestorDeProyectos));
		var (subject, subjectUser) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db, managerId: manager.Id));
		var (_, reporterUser) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db));
		var (_, hrUser) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.Rrhh));
		var reporter = await LoginAsync(reporterUser.UserName);
		var managerClient = await LoginAsync(managerUser.UserName);
		var subjectClient = await LoginAsync(subjectUser.UserName);
		var hr = await LoginAsync(hrUser.UserName);

		var confidential = await reporter.PostOkAsync<IncidentDto>("/api/incidencias/incidents", Request(subject.Id, true, IncidentSeverityLevel.High));
		var open = await reporter.PostOkAsync<IncidentDto>("/api/incidencias/incidents", Request(subject.Id, false));
		Assert.Equal(IncidentState.Open, confidential.State);
		Assert.False(confidential.Can.Manage);
		Assert.True(confidential.Can.AddNote);

		// HR is notified of every new incident.
		var notified = await _api.WithDbAsync(db => db.Set<Notification>().CountAsync(n => n.UserId == hrUser.Id && n.Kind == "incidents.created"));
		Assert.Equal(2, notified);

		// The manager of the person sees only the non confidential one; the person involved sees none.
		var managerList = await managerClient.GetOkAsync<PagedResult<IncidentListItemDto>>($"/api/incidencias/incidents?subjectPersonId={subject.Id}");
		Assert.Equal([open.Id], managerList.Items.Select(i => i.Id));
		Assert.Equal(HttpStatusCode.NotFound, (await managerClient.GetAsync($"/api/incidencias/incidents/{confidential.Id}")).StatusCode);
		Assert.Empty((await subjectClient.GetOkAsync<PagedResult<IncidentListItemDto>>($"/api/incidencias/incidents?subjectPersonId={subject.Id}")).Items);
		Assert.Equal(HttpStatusCode.NotFound, (await subjectClient.GetAsync($"/api/incidencias/incidents/{open.Id}")).StatusCode);

		// The reporter and HR see both.
		var mine = await reporter.GetOkAsync<PagedResult<IncidentListItemDto>>("/api/incidencias/incidents?reportedByMe=true");
		Assert.Contains(mine.Items, i => i.Id == confidential.Id);
		var hrView = await hr.GetOkAsync<IncidentDto>($"/api/incidencias/incidents/{confidential.Id}");
		Assert.True(hrView.Can.Manage);
	}

	[Fact]
	public async Task Hr_resolves_with_a_closing_note_and_the_reporter_is_notified()
	{
		var subject = await _api.WithDbAsync(db => TestData.PersonAsync(db));
		var (_, reporterUser) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db));
		var (_, hrUser) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.Rrhh));
		var reporter = await LoginAsync(reporterUser.UserName);
		var hr = await LoginAsync(hrUser.UserName);
		var incident = await reporter.PostOkAsync<IncidentDto>("/api/incidencias/incidents", Request(subject.Id, false));

		// Only HR changes the state.
		Assert.Equal(HttpStatusCode.Forbidden,
			(await reporter.PostAsJsonAsync($"/api/incidencias/incidents/{incident.Id}/state", new ChangeIncidentStateRequest { State = IncidentState.InReview })).StatusCode);

		var inReview = await hr.PostOkAsync<IncidentDto>($"/api/incidencias/incidents/{incident.Id}/state", new ChangeIncidentStateRequest { State = IncidentState.InReview });
		Assert.Equal(IncidentState.InReview, inReview.State);
		await Problemas.AssertProblemaAsync(
			await hr.PostAsJsonAsync($"/api/incidencias/incidents/{incident.Id}/state", new ChangeIncidentStateRequest { State = IncidentState.Resolved }),
			HttpStatusCode.BadRequest, ErrorCodes.Incidents.ResolutionNoteRequired);

		var resolved = await hr.PostOkAsync<IncidentDto>($"/api/incidencias/incidents/{incident.Id}/state",
			new ChangeIncidentStateRequest { State = IncidentState.Resolved, Note = "Se habló con la persona y se acordó un plan." });
		Assert.Equal(IncidentState.Resolved, resolved.State);
		Assert.NotNull(resolved.ResolvedAt);
		Assert.Contains(resolved.Notes, n => n.Body.Contains("plan", StringComparison.Ordinal));
		Assert.True(await _api.WithDbAsync(db => db.Set<Notification>().AnyAsync(n => n.UserId == reporterUser.Id && n.Kind == "incidents.stateChanged")));

		var note = await reporter.PostOkAsync<IncidentNoteDto>($"/api/incidencias/incidents/{incident.Id}/notes", new AddIncidentNoteRequest { Body = "Gracias." });
		Assert.Equal("Gracias.", note.Body);
		Assert.Equal(resolved.Notes.Count + 1, (await hr.GetOkAsync<IncidentDto>($"/api/incidencias/incidents/{incident.Id}")).Notes.Count);

		var summary = await hr.GetOkAsync<IncidentSummaryDto>("/api/incidencias/summary");
		Assert.True(summary.ResolvedLast30Days >= 1);
	}

	[Fact]
	public async Task Reporting_requires_permission_and_another_person()
	{
		var (me, meUser) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db));
		var noRoleUser = await _api.WithDbAsync(db => TestData.UserAsync(db, roles: []));
		var client = await LoginAsync(meUser.UserName);
		var noRole = await LoginAsync(noRoleUser.UserName);

		await Problemas.AssertProblemaAsync(await client.PostAsJsonAsync("/api/incidencias/incidents", Request(me.Id, false)), HttpStatusCode.BadRequest, ErrorCodes.Incidents.SelfReport);
		await Problemas.AssertProblemaAsync(await client.PostAsJsonAsync("/api/incidencias/incidents", Request(Guid.NewGuid(), false)), HttpStatusCode.BadRequest, ErrorCodes.Incidents.PersonNotFound);
		Assert.Equal(HttpStatusCode.Forbidden, (await noRole.GetAsync("/api/incidencias/incidents")).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await noRole.PostAsJsonAsync("/api/incidencias/incidents", Request(me.Id, false))).StatusCode);
	}
}
