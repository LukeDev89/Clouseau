using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Quorum.Contracts.Security;
using Quorum.Model.Boards;
using Quorum.Testing;
using Quorum.UiE2E.Infrastructure;
using static Microsoft.Playwright.Assertions;

namespace Quorum.UiE2E.People;

/// <summary>Team scope seen from the UI: each user only finds the people, projects and board connections of their teams.</summary>
[Collection(UiCollection.Name)]
public class TeamScopeUiTests(UiFixture fixture)
{
	private static async Task LoginAsync(IPage page, string user)
	{
		await page.GotoAsync("/login");
		await page.Locator("#user").WaitForAsync(new() { Timeout = 180_000 });
		await page.Locator("#user").FillAsync(user);
		await page.Locator("#password").FillAsync(TestData.DefaultPassword);
		await page.GetByTestId("login-login").ClickAsync();
		await Expect(page).ToHaveURLAsync(new Regex("/$"));
	}

	[Fact]
	public async Task A_collaborator_in_two_teams_only_sees_the_people_and_projects_of_those_teams()
	{
		var (userName, mateA, mateB, stranger, projectA, projectB, projectC) = await fixture.Api.WithDbAsync(async db =>
		{
			var me = await TestData.PersonAsync(db, TestData.Unique("Yo"));
			var user = await TestData.UserAsync(db, personId: me.Id, roles: QuorumPermissions.Roles.Collaborator);
			var a = await TestData.PersonAsync(db, TestData.Unique("CompaA"));
			var b = await TestData.PersonAsync(db, TestData.Unique("CompaB"));
			var c = await TestData.PersonAsync(db, TestData.Unique("Ajena"));
			var teamA = await TestData.TeamAsync(db, null, me.Id, a.Id);
			var teamB = await TestData.TeamAsync(db, null, me.Id, b.Id);
			var teamC = await TestData.TeamAsync(db, null, c.Id);
			var pa = await TestData.TeamProjectAsync(db, teamA.Id);
			var pb = await TestData.TeamProjectAsync(db, teamB.Id);
			var pc = await TestData.TeamProjectAsync(db, teamC.Id);
			return (user.UserName, a.FirstName, b.FirstName, c.FirstName, pa.Code, pb.Code, pc.Code);
		});

		var page = await fixture.NewPageAsync();
		await LoginAsync(page, userName);

		await page.GotoAsync("/people");
		await Expect(page.Locator(".person-name").Filter(new() { HasText = mateA })).ToBeVisibleAsync();
		await Expect(page.Locator(".person-name").Filter(new() { HasText = mateB })).ToBeVisibleAsync();
		await Expect(page.Locator(".person-name").Filter(new() { HasText = stranger })).ToHaveCountAsync(0);

		await page.GotoAsync("/projects");
		await Expect(page.GetByTestId("project-card").Filter(new() { HasText = projectA })).ToBeVisibleAsync();
		await Expect(page.GetByTestId("project-card").Filter(new() { HasText = projectB })).ToBeVisibleAsync();
		await Expect(page.GetByTestId("project-card").Filter(new() { HasText = projectC })).ToHaveCountAsync(0);
	}

	[Fact]
	public async Task A_lead_only_manages_the_board_connections_of_their_team()
	{
		var (userName, teamName, ownName, foreignName) = await fixture.Api.WithDbAsync(async db =>
		{
			var lead = await TestData.PersonAsync(db, TestData.Unique("Lider"));
			var user = await TestData.UserAsync(db, personId: lead.Id, roles: QuorumPermissions.Roles.ProjectManager);
			var own = await TestData.TeamAsync(db, lead.Id);
			var other = await TestData.TeamAsync(db, null);
			var mine = new BoardConnection { TeamId = own.Id, Name = TestData.Unique("Tablero propio"), Provider = BoardProvider.AzureDevOps, BaseUrl = "https://dev.azure.com/propio" };
			var foreign = new BoardConnection { TeamId = other.Id, Name = TestData.Unique("Tablero ajeno"), Provider = BoardProvider.AzureDevOps, BaseUrl = "https://dev.azure.com/ajeno" };
			db.AddRange(mine, foreign);
			await db.SaveChangesAsync();
			return (user.UserName, own.Name, mine.Name, foreign.Name);
		});

		var page = await fixture.NewPageAsync();
		await LoginAsync(page, userName);
		await page.GotoAsync("/settings/boards");

		var own = page.GetByTestId("connection-card").Filter(new() { HasText = ownName });
		await Expect(own).ToBeVisibleAsync();
		await Expect(own.GetByTestId("connection-team")).ToContainTextAsync(teamName);
		await Expect(own.GetByTestId("connection-edit")).ToBeVisibleAsync();
		await Expect(page.GetByTestId("connection-card").Filter(new() { HasText = foreignName })).ToHaveCountAsync(0);

		// A new connection goes to the team they lead (the only one offered).
		var newName = TestData.Unique("Tablero nuevo");
		await page.GetByTestId("board-new").ClickAsync();
		await Expect(page.GetByTestId("connection-team-select")).ToHaveValueAsync(teamName);
		await page.Locator("#connection-name").FillAsync(newName);
		await page.Locator("#connection-url").FillAsync("https://dev.azure.com/nuevo");
		await page.Locator("#connection-token").FillAsync("pat-ui");
		await page.GetByTestId("connection-save").ClickAsync();
		var created = page.GetByTestId("connection-card").Filter(new() { HasText = newName });
		await Expect(created).ToBeVisibleAsync();
		await Expect(created.GetByTestId("connection-team")).ToContainTextAsync(teamName);
	}

	[Fact]
	public async Task Management_completes_the_rag_of_a_project_of_any_team()
	{
		var (userName, projectCode) = await fixture.Api.WithDbAsync(async db =>
		{
			var manager = await TestData.PersonAsync(db, TestData.Unique("Gerente"));
			var user = await TestData.UserAsync(db, personId: manager.Id, roles: QuorumPermissions.Roles.Management);
			var lead = await TestData.PersonAsync(db, TestData.Unique("LiderRag"));
			var team = await TestData.TeamAsync(db, lead.Id);
			var project = await TestData.TeamProjectAsync(db, team.Id, lead.Id);
			return (user.UserName, project.Code);
		});

		var page = await fixture.NewPageAsync();
		await LoginAsync(page, userName);
		await page.GotoAsync("/reports/rag");
		await page.Locator("[data-testid='rag-search'] input, input[data-testid='rag-search']").FillAsync(projectCode);
		var row = page.Locator("tr").Filter(new() { Has = page.GetByTestId("rag-row").Filter(new() { HasText = projectCode }) });
		await Expect(row).ToContainTextAsync("Sin reporte");
		await row.ClickAsync();

		await Expect(page).ToHaveURLAsync(new Regex("/reports/rag/[0-9a-f-]+"));
		await page.Locator("textarea[data-testid='rag-summary'], [data-testid='rag-summary'] textarea").FillAsync("Revisado por gerencia.");
		await page.GetByTestId("rag-publish").ClickAsync();
		await page.GetByTestId("confirm-accept").ClickAsync();
		await Expect(page.GetByText(new Regex("Publicado\\.")).First).ToBeVisibleAsync();

		await page.GotoAsync("/reports/rag");
		await page.Locator("[data-testid='rag-search'] input, input[data-testid='rag-search']").FillAsync(projectCode);
		await Expect(row).Not.ToContainTextAsync("Sin reporte");
	}
}
