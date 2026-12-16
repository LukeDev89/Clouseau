using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Quorum.Contracts.Seguridad;
using Quorum.Testing;
using Quorum.UiE2E.Infraestructura;
using static Microsoft.Playwright.Assertions;

namespace Quorum.UiE2E.Reportes;

[Collection(UiCollection.Name)]
public class RagUiTests(UiFixture fixture)
{
	private static async Task LoginAsync(IPage page, string user)
	{
		await page.GotoAsync("/login");
		await page.Locator("#usuario").FillAsync(user);
		await page.Locator("#contrasena").FillAsync(TestData.DefaultPassword);
		await page.GetByTestId("login-ingresar").ClickAsync();
		await Expect(page).ToHaveURLAsync(new Regex("/$"));
	}

	[Fact]
	public async Task Manager_opens_portfolio_writes_weekly_rag_and_publishes_it()
	{
		var (userName, projectCode, otherCode) = await fixture.Api.WithDbAsync(async db =>
		{
			var manager = await TestData.PersonAsync(db, "Gestora");
			var member = await TestData.PersonAsync(db, "Integrante");
			var user = await TestData.UserAsync(db, personId: manager.Id, roles: QuorumPermissions.Roles.GestorDeProyectos);
			await TestData.UserAsync(db, personId: member.Id, roles: QuorumPermissions.Roles.Colaborador);
			var project = await TestData.ProjectAsync(db, manager.Id, member.Id);
			var other = await TestData.ProjectAsync(db);
			return (user.UserName, project.Code, other.Code);
		});

		var page = await fixture.NewPageAsync();
		await LoginAsync(page, userName);

		// Reports home: the manager sees the RAG and hours cards, not costs or profitability.
		await page.GotoAsync("/reportes");
		await Expect(page.GetByTestId("reporte-Rag")).ToBeVisibleAsync();
		await Expect(page.GetByTestId("reporte-Horas")).ToBeVisibleAsync();
		await Expect(page.GetByTestId("reporte-Rentabilidad")).ToHaveCountAsync(0);
		await page.GetByTestId("reporte-Rag").ClickAsync();

		// Portfolio: only the managed project, without a report yet.
		await Expect(page).ToHaveURLAsync(new Regex("/reportes/rag$"));
		var row = page.GetByTestId("rag-fila").Filter(new() { HasText = projectCode });
		await Expect(row).ToContainTextAsync("Sin reporte");
		await Expect(page.GetByTestId("rag-fila").Filter(new() { HasText = otherCode })).ToHaveCountAsync(0);
		await row.ClickAsync();

		// Weekly report: factors are listed, the summary is written and the report is published.
		await Expect(page).ToHaveURLAsync(new Regex("/reportes/rag/[0-9a-f-]+"));
		await Expect(page.GetByTestId("rag-factor").First).ToBeVisibleAsync();
		await page.Locator("textarea[data-testid='rag-resumen'], [data-testid='rag-resumen'] textarea").FillAsync("Semana tranquila, sin bloqueos.");
		await page.GetByTestId("rag-publicar").ClickAsync();
		await page.GetByTestId("confirmar-aceptar").ClickAsync();
		await Expect(page.GetByText(new Regex("Publicado\\.")).First).ToBeVisibleAsync();
		await Expect(page.GetByText(new Regex("^Publicado ")).First).ToBeVisibleAsync();
		await Expect(page.GetByTestId("rag-timeline").Locator(".rag-week.selected:not(.none)")).ToHaveCountAsync(1);

		// Back in the portfolio the project shows the published status.
		await page.GotoAsync("/reportes/rag");
		await Expect(page.GetByTestId("rag-fila").Filter(new() { HasText = projectCode })).Not.ToContainTextAsync("Sin reporte");
	}
}
