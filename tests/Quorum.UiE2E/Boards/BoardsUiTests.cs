using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using Quorum.Contracts.Security;
using Quorum.Model.Projects;
using Quorum.Model.Boards;
using Quorum.Testing;
using Quorum.UiE2E.Infrastructure;
using static Microsoft.Playwright.Assertions;

namespace Quorum.UiE2E.Boards;

[Collection(UiCollection.Name)]
public class BoardsUiTests(UiFixture fixture)
{
	[Fact]
	public async Task Admin_creates_tests_and_syncs_an_Azure_DevOps_connection()
	{
		await using var azure = await FakeAzureDevOps.StartAsync();
		var userName = TestData.Unique("ui-tableros");
		var (project, team) = await fixture.Api.WithDbAsync(async db =>
		{
			await TestData.UserAsync(db, userName, roles: QuorumPermissions.Roles.Administrator);
			var owner = await TestData.TeamAsync(db, null);
			return (await TestData.TeamProjectAsync(db, owner.Id), owner);
		});
		var connectionName = TestData.Unique("Azure UI");

		var page = await fixture.NewPageAsync();
		await page.GotoAsync("/login");
		// The first load of the run downloads and starts the WebAssembly runtime: more margin than the default.
		await page.Locator("#user").WaitForAsync(new() { Timeout = 180_000 });
		await page.Locator("#user").FillAsync(userName);
		await page.Locator("#password").FillAsync(TestData.DefaultPassword);
		await page.GetByTestId("login-login").ClickAsync();
		await Expect(page).ToHaveURLAsync(new Regex("/$"));

		await page.GotoAsync("/settings/boards");
		await Expect(page.Locator(".q-topbar-title")).ToContainTextAsync("Tableros");

		// New connection: test it before saving.
		await page.GetByTestId("board-new").ClickAsync();
		// The connection belongs to a team: the administrator picks any.
		await page.GetByTestId("connection-team-select").ClickAsync();
		await page.Locator(".mud-popover-open .mud-list-item").Filter(new() { HasText = team.Name }).ClickAsync();
		await page.Locator("#connection-name").FillAsync(connectionName);
		await page.Locator("#connection-url").FillAsync(azure.OrganizationUrl);
		await page.Locator("#connection-token").FillAsync(FakeAzureDevOps.Pat);
		await page.GetByTestId("connection-test").ClickAsync();
		await Expect(page.GetByTestId("test-result")).ToContainTextAsync("Conexión correcta");
		await page.GetByTestId("connection-save").ClickAsync();

		var card = page.GetByTestId("connection-card").Filter(new() { HasText = connectionName });
		await Expect(card).ToBeVisibleAsync();
		await Expect(card.GetByTestId("connection-team")).ToContainTextAsync(team.Name);
		await Expect(card.GetByTestId("connection-sync-state")).ToContainTextAsync("Todavía no se sincronizó");

		// The project link (its form is covered by the integration tests).
		await fixture.Api.WithDbAsync(async db =>
		{
			var connection = await db.Set<BoardConnection>().SingleAsync(c => c.Name == connectionName);
			db.Add(new ProjectBoardLink
			{
				ProjectId = project.Id, BoardConnectionId = connection.Id, ExternalProjectId = FakeAzureDevOps.ProjectId, ExternalProjectName = "Quorum UI",
			});
			await db.SaveChangesAsync();
		});
		await page.ReloadAsync();

		// Sync now: status and active tasks are updated.
		await card.GetByTestId("connection-sync").ClickAsync();
		await Expect(card.GetByTestId("connection-sync-state")).ToContainTextAsync("Correcta");
		await Expect(card).ToContainTextAsync("2 tareas activas");

		// History drawer.
		await card.GetByTestId("connection-history").ClickAsync();
		await Expect(page.GetByText($"Historial de {connectionName}")).ToBeVisibleAsync();
		await Expect(page.Locator("td").Filter(new() { HasText = "Correcta" }).First).ToBeVisibleAsync();

		// Links page of the connection.
		await page.ReloadAsync();
		await card.GetByTestId("connection-links").ClickAsync();
		await Expect(page).ToHaveURLAsync(new Regex("/settings/boards/.+/links$"));
		await Expect(page.GetByTestId("link-external")).ToHaveTextAsync("Quorum UI");
	}
}
