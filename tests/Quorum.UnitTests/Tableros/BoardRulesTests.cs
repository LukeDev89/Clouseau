using System.Net;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;
using Quorum.Model.Tableros;
using Quorum.Services.Tableros;
using Quorum.Services.Tableros.Providers;

namespace Quorum.UnitTests.Tableros;

public class BoardRulesTests
{
	[Theory]
	[InlineData("New", StateCategory.ToDo)]
	[InlineData("To Do", StateCategory.ToDo)]
	[InlineData("Proposed", StateCategory.ToDo)]
	[InlineData("Approved", StateCategory.ToDo)]
	[InlineData("Active", StateCategory.InProgress)]
	[InlineData("Committed", StateCategory.InProgress)]
	[InlineData("In Progress", StateCategory.InProgress)]
	[InlineData("Doing", StateCategory.InProgress)]
	[InlineData("Resolved", StateCategory.Done)]
	[InlineData("Closed", StateCategory.Done)]
	[InlineData("Done", StateCategory.Done)]
	[InlineData("Removed", StateCategory.Done)]
	[InlineData(null, StateCategory.ToDo)]
	public void Azure_states_are_normalized(string? state, StateCategory expected) =>
		Assert.Equal(expected, StateCategoryMapper.FromAzure(state));

	[Theory]
	[InlineData("new", "Tareas por hacer", StateCategory.ToDo)]
	[InlineData("indeterminate", "En curso", StateCategory.InProgress)]
	[InlineData("done", "Listo", StateCategory.Done)]
	[InlineData(null, "Done", StateCategory.Done)]
	public void Jira_states_are_normalized_by_category(string? category, string status, StateCategory expected) =>
		Assert.Equal(expected, StateCategoryMapper.FromJira(category, status));

	[Fact]
	public void Only_the_removed_state_deactivates_an_azure_item()
	{
		Assert.True(StateCategoryMapper.IsAzureRemoved("Removed"));
		Assert.False(StateCategoryMapper.IsAzureRemoved("Closed"));
	}

	[Fact]
	public void The_token_is_encrypted_and_only_the_boards_purpose_reads_it()
	{
		var provider = new EphemeralDataProtectionProvider();
		var protector = new BoardTokenProtector(provider);

		var encrypted = protector.Protect("pat-secreto");

		Assert.NotEqual("pat-secreto", encrypted);
		Assert.DoesNotContain("pat-secreto", encrypted, StringComparison.Ordinal);
		Assert.Equal("pat-secreto", protector.Unprotect(encrypted));
		Assert.Throws<System.Security.Cryptography.CryptographicException>(() => provider.CreateProtector("Quorum.Correo").Unprotect(encrypted));
		Assert.Equal("pat-secreto", provider.CreateProtector("Quorum.Tableros").Unprotect(encrypted));
	}

	[Fact]
	public void A_token_that_cannot_be_decrypted_is_null()
	{
		var protector = new BoardTokenProtector(new EphemeralDataProtectionProvider());
		var other = new BoardTokenProtector(new EphemeralDataProtectionProvider()).Protect("x");

		Assert.Null(protector.Unprotect(other));
		Assert.Null(protector.Unprotect(null));
	}

	[Fact]
	public void The_credentials_do_not_print_the_token()
	{
		var credentials = new BoardCredentials(BoardProvider.Jira, "https://x.atlassian.net", "a@b.test", "token-secreto");
		Assert.DoesNotContain("token-secreto", credentials.ToString(), StringComparison.Ordinal);
	}

	[Fact]
	public void The_assignee_is_found_by_external_id_then_account_email_then_person_email()
	{
		var byId = Guid.NewGuid();
		var byAccountEmail = Guid.NewGuid();
		var byPersonEmail = Guid.NewGuid();
		var map = new PeopleMap();
		map.AddPersonEmail("ana@bassline.test", byPersonEmail);
		map.AddPersonEmail("beto@bassline.test", byPersonEmail);
		map.AddAccount("712020:aa11", null, byId);
		map.AddAccount("otro-id", "ANA@bassline.test", byAccountEmail);

		Assert.Equal(byId, map.Find("712020:aa11", "ana@bassline.test"));
		Assert.Equal(byAccountEmail, map.Find("desconocido", "ana@bassline.test"));
		Assert.Equal(byPersonEmail, map.Find(null, "Beto@Bassline.test"));
		Assert.Null(map.Find("nadie", "nadie@bassline.test"));
		Assert.Null(map.Find(null, null));
	}

	[Theory]
	[InlineData("https://dev.azure.com/bassline", true)]
	[InlineData("https://bassline.atlassian.net/", true)]
	[InlineData("http://127.0.0.1:5000/org", true)]
	[InlineData("http://dev.azure.com/bassline", false)]
	[InlineData("https://user:pass@dev.azure.com/bassline", false)]
	[InlineData("https://dev.azure.com/bassline?x=1", false)]
	[InlineData("dev.azure.com/bassline", false)]
	[InlineData("", false)]
	public void The_base_url_must_be_https(string url, bool valid) => Assert.Equal(valid, BoardUrls.IsValid(url));

	[Theory]
	[InlineData("2026-12-09T11:20:31.000-0300", 2026, 12, 9, 14, 20)]
	[InlineData("2026-12-09T14:30:12.45Z", 2026, 12, 9, 14, 30)]
	[InlineData("2026-12-09T09:00:00.000+0000", 2026, 12, 9, 9, 0)]
	public void Board_instants_are_parsed_to_utc(string text, int y, int m, int d, int h, int min)
	{
		var parsed = BoardHttpProvider.ParseInstant(text);
		Assert.NotNull(parsed);
		Assert.Equal(new DateTime(y, m, d, h, min, 0), new DateTime(parsed.Value.UtcDateTime.Year, parsed.Value.UtcDateTime.Month, parsed.Value.UtcDateTime.Day,
			parsed.Value.UtcDateTime.Hour, parsed.Value.UtcDateTime.Minute, 0));
	}

	[Fact]
	public async Task A_transient_failure_of_a_get_is_retried()
	{
		var server = new FakeBoardServer();
		var calls = 0;
		server.On(HttpMethod.Get, "/rest/api/3/project/search", _ => ++calls < 3
			? FakeBoardServer.Json("""{"errorMessages":["Service unavailable"]}""", HttpStatusCode.ServiceUnavailable)
			: FakeBoardServer.Json(BoardSamples.JiraProjects));
		var provider = new JiraBoardProvider(server.Factory(maxRetries: 3), NullLogger<JiraBoardProvider>.Instance);

		var projects = await provider.GetProjectsAsync(new BoardCredentials(BoardProvider.Jira, "https://x.atlassian.net", "a@b.test", "t"));

		Assert.Equal(2, projects.Count);
		Assert.Equal(3, calls);
	}

	[Fact]
	public async Task A_failed_worklog_post_is_not_retried_but_a_429_is()
	{
		var server = new FakeBoardServer();
		var posts = 0;
		server.On(HttpMethod.Post, "/rest/api/3/issue/QRM-1/worklog", _ => ++posts == 1
			? FakeBoardServer.Json("""{"errorMessages":["Rate limit"]}""", HttpStatusCode.TooManyRequests)
			: FakeBoardServer.Json("""{"errorMessages":["Internal error"]}""", HttpStatusCode.InternalServerError));
		var provider = new JiraBoardProvider(server.Factory(maxRetries: 3), NullLogger<JiraBoardProvider>.Instance);

		var ex = await Assert.ThrowsAsync<BoardProviderException>(() =>
			provider.PushWorklogAsync(new BoardCredentials(BoardProvider.Jira, "https://x.atlassian.net", "a@b.test", "t"), new WorklogPush("1", "QRM-1", new DateOnly(2026, 12, 9), 1m, null)));

		Assert.Equal(2, posts);
		Assert.Equal(500, ex.StatusCode);
		Assert.Equal(BoardErrorKind.Remote, ex.Kind);
	}

	[Fact]
	public void The_remote_error_text_is_read_from_azure_and_jira()
	{
		Assert.Equal("TF401232: Work item 9 does not exist.", BoardHttpProvider.RemoteMessage("""{"$id":"1","message":"TF401232: Work item 9 does not exist."}"""));
		Assert.Equal("La consulta JQL no es válida. jql: campo desconocido", BoardHttpProvider.RemoteMessage("""{"errorMessages":["La consulta JQL no es válida."],"errors":{"jql":"campo desconocido"}}"""));
		Assert.Null(BoardHttpProvider.RemoteMessage("<html></html>"));
	}

	[Fact]
	public void Without_an_active_sprint_the_latest_one_is_chosen()
	{
		using var doc = System.Text.Json.JsonDocument.Parse("""
			[{"id":1,"name":"S1","state":"closed","startDate":"2026-11-01T00:00:00.000Z","endDate":"2026-11-14T00:00:00.000Z"},
			 {"id":2,"name":"S2","state":"future","startDate":"2026-12-21T00:00:00.000Z","endDate":"2027-01-04T00:00:00.000Z"}]
			""");
		var sprint = JiraBoardProvider.PickSprint(doc.RootElement);
		Assert.Equal("S2", sprint?.Name);
		Assert.Null(JiraBoardProvider.PickSprint(null));
	}
}
