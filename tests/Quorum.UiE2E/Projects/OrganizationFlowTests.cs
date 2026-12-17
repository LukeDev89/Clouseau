using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Quorum.Contracts.Security;
using Quorum.Testing;
using Quorum.UiE2E.Infrastructure;
using static Microsoft.Playwright.Assertions;

namespace Quorum.UiE2E.Projects;

[Collection(UiCollection.Name)]
public class OrganizationFlowTests(UiFixture fixture)
{
	private static async Task SignInAsync(IPage page, string user)
	{
		await page.GotoAsync("/login");
		await page.Locator("#user").FillAsync(user);
		await page.Locator("#password").FillAsync(TestData.DefaultPassword);
		await page.GetByTestId("login-login").ClickAsync();
		await Expect(page).ToHaveURLAsync(new Regex("/$"));
	}

	[Fact]
	public async Task Admin_creates_a_person_and_a_project_and_assigns_the_person()
	{
		var admin = await fixture.Api.WithDbAsync(async db =>
		{
			await TestData.JobRoleAsync(db);
			return await TestData.UserAsync(db, roles: QuorumPermissions.Roles.Administrator);
		});
		var lastName = TestData.Unique("Ui");
		var code = TestData.Unique("UI").ToUpperInvariant();
		var page = await fixture.NewPageAsync();
		await SignInAsync(page, admin.UserName);

		// New person from the directory: lands on the person card.
		await page.GotoAsync("/people");
		await page.GetByTestId("person-new").ClickAsync();
		await page.Locator("#person-name").FillAsync("Lara");
		await page.Locator("#person-last-name").FillAsync(lastName);
		await page.Locator("#person-mail").FillAsync($"{lastName.ToLowerInvariant()}@quorum.test");
		await page.GetByTestId("person-save").ClickAsync();
		// The admin is offered to give access; later (see People/PersonAccessUiTests).
		await page.GetByTestId("confirm-cancel").ClickAsync();
		await Expect(page).ToHaveURLAsync(new Regex("/people/[0-9a-f-]{36}$"));
		await Expect(page.GetByTestId("person-pageHeader")).ToContainTextAsync(lastName);

		// New project from the list: lands on the project card.
		await page.GotoAsync("/projects");
		await Expect(page.Locator(".q-topbar-title")).ToContainTextAsync("Proyectos");
		await page.GetByTestId("project-new").ClickAsync();
		await page.Locator("#project-code").FillAsync(code);
		await page.Locator("#project-name").FillAsync("Portal de prueba");
		await page.GetByTestId("project-save").ClickAsync();
		await Expect(page).ToHaveURLAsync(new Regex("/projects/[0-9a-f-]{36}$"));
		await Expect(page.GetByTestId("project-pageHeader")).ToContainTextAsync("Portal de prueba");

		// Assign the new person at 50 %.
		await page.GetByRole(AriaRole.Tab, new() { Name = "Asignaciones" }).ClickAsync();
		await page.GetByTestId("assignment-new").ClickAsync();
		var selector = page.Locator(".mud-drawer--open input").First;
		await selector.FillAsync(lastName);
		await page.Locator(".mud-popover-open .mud-list-item").Filter(new() { HasText = lastName }).First.ClickAsync();
		await page.GetByLabel("% planificado").FillAsync("50");
		await page.GetByLabel("% vendido").FillAsync("50");
		await page.GetByTestId("assignment-save").ClickAsync();
		await Expect(page.GetByTestId("assignments")).ToContainTextAsync(lastName);

		// The project shows up in the list as a card.
		await page.GotoAsync("/projects");
		await page.GetByPlaceholder("Buscar por código, nombre o cliente").FillAsync(code);
		await Expect(page.GetByTestId("project-card").Filter(new() { HasText = code })).ToBeVisibleAsync();
	}
}
