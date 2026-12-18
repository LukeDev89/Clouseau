using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Quorum.Contracts.Security;
using Quorum.Testing;
using Quorum.UiE2E.Infrastructure;
using static Microsoft.Playwright.Assertions;

namespace Quorum.UiE2E.Reports;

[Collection(UiCollection.Name)]
public class RagUiTests(UiFixture fixture)
{
	private static async Task LoginAsync(IPage page, string user)
	{
		await page.GotoAsync("/login");
		await page.Locator("#user").FillAsync(user);
		await page.Locator("#password").FillAsync(TestData.DefaultPassword);
		await page.GetByTestId("login-login").ClickAsync();
		await Expect(page).ToHaveURLAsync(new Regex("/$"));
	}

	[Fact]
	public async Task Manager_opens_portfolio_writes_weekly_rag_and_publishes_it()
	{
		var (userName, projectCode, otherCode) = await fixture.Api.WithDbAsync(async db =>
		{
			var manager = await TestData.PersonAsync(db, "Gestora");
			var member = await TestData.PersonAsync(db, "Integrante");
			var user = await TestData.UserAsync(db, personId: manager.Id, roles: QuorumPermissions.Roles.ProjectManager);
			await TestData.UserAsync(db, personId: member.Id, roles: QuorumPermissions.Roles.Collaborator);
			var project = await TestData.ProjectAsync(db, manager.Id, member.Id);
			var other = await TestData.ProjectAsync(db);
			return (user.UserName, project.Code, other.Code);
		});

		var page = await fixture.NewPageAsync();
		await LoginAsync(page, userName);

		// Reports home: the manager sees the RAG and hours cards, not costs or profitability.
		await page.GotoAsync("/reports");
		await Expect(page.GetByTestId("report-Rag")).ToBeVisibleAsync();
		await Expect(page.GetByTestId("report-Hours")).ToBeVisibleAsync();
		await Expect(page.GetByTestId("report-Profitability")).ToHaveCountAsync(0);
		await page.GetByTestId("report-Rag").ClickAsync();

		// Portfolio: only the managed project, without a report yet.
		await Expect(page).ToHaveURLAsync(new Regex("/reports/rag$"));
		var row = PortfolioRow(page, projectCode);
		await Expect(row).ToContainTextAsync("Sin reporte");
		await Expect(PortfolioRow(page, otherCode)).ToHaveCountAsync(0);
		await row.ClickAsync();

		// Weekly report: factors are listed, the summary is written and the report is published.
		await Expect(page).ToHaveURLAsync(new Regex("/reports/rag/[0-9a-f-]+"));
		await Expect(page.GetByTestId("rag-factor").First).ToBeVisibleAsync();
		await page.Locator("textarea[data-testid='rag-summary'], [data-testid='rag-summary'] textarea").FillAsync("Semana tranquila, sin bloqueos.");
		await page.GetByTestId("rag-publish").ClickAsync();
		await page.GetByTestId("confirm-accept").ClickAsync();
		await Expect(page.GetByText(new Regex("Publicado\\.")).First).ToBeVisibleAsync();
		await Expect(page.GetByText(new Regex("^Publicado ")).First).ToBeVisibleAsync();
		await Expect(page.GetByTestId("rag-timeline").Locator(".rag-week.selected:not(.none)")).ToHaveCountAsync(1);

		// Back in the portfolio the project shows the published status.
		await page.GotoAsync("/reports/rag");
		await Expect(PortfolioRow(page, projectCode)).Not.ToContainTextAsync("Sin reporte");
	}

	/// <summary>Row of the portfolio table of a project (the test id marks the project cell).</summary>
	private static ILocator PortfolioRow(IPage page, string projectCode) =>
		page.Locator("tr").Filter(new() { Has = page.GetByTestId("rag-row").Filter(new() { HasText = projectCode }) });
}
