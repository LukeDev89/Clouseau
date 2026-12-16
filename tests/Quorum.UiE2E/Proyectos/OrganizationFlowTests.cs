using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Quorum.Contracts.Seguridad;
using Quorum.Testing;
using Quorum.UiE2E.Infraestructura;
using static Microsoft.Playwright.Assertions;

namespace Quorum.UiE2E.Proyectos;

[Collection(UiCollection.Name)]
public class OrganizationFlowTests(UiFixture fixture)
{
	private static async Task SignInAsync(IPage page, string user)
	{
		await page.GotoAsync("/login");
		await page.Locator("#usuario").FillAsync(user);
		await page.Locator("#contrasena").FillAsync(TestData.DefaultPassword);
		await page.GetByTestId("login-ingresar").ClickAsync();
		await Expect(page).ToHaveURLAsync(new Regex("/$"));
	}

	[Fact]
	public async Task Admin_creates_a_person_and_a_project_and_assigns_the_person()
	{
		var admin = await fixture.Api.WithDbAsync(async db =>
		{
			await TestData.JobRoleAsync(db);
			return await TestData.UserAsync(db, roles: QuorumPermissions.Roles.Administrador);
		});
		var lastName = TestData.Unique("Ui");
		var code = TestData.Unique("UI").ToUpperInvariant();
		var page = await fixture.NewPageAsync();
		await SignInAsync(page, admin.UserName);

		// New person from the directory: lands on the person card.
		await page.GotoAsync("/personas");
		await page.GetByTestId("persona-nueva").ClickAsync();
		await page.Locator("#persona-nombre").FillAsync("Lara");
		await page.Locator("#persona-apellido").FillAsync(lastName);
		await page.Locator("#persona-correo").FillAsync($"{lastName.ToLowerInvariant()}@quorum.test");
		await page.GetByTestId("persona-guardar").ClickAsync();
		await Expect(page).ToHaveURLAsync(new Regex("/personas/[0-9a-f-]{36}$"));
		await Expect(page.GetByTestId("persona-encabezado")).ToContainTextAsync(lastName);

		// New project from the list: lands on the project card.
		await page.GotoAsync("/proyectos");
		await Expect(page.Locator(".q-topbar-title")).ToContainTextAsync("Proyectos");
		await page.GetByTestId("proyecto-nuevo").ClickAsync();
		await page.Locator("#proyecto-codigo").FillAsync(code);
		await page.Locator("#proyecto-nombre").FillAsync("Portal de prueba");
		await page.GetByTestId("proyecto-guardar").ClickAsync();
		await Expect(page).ToHaveURLAsync(new Regex("/proyectos/[0-9a-f-]{36}$"));
		await Expect(page.GetByTestId("proyecto-encabezado")).ToContainTextAsync("Portal de prueba");

		// Assign the new person at 50 %.
		await page.GetByRole(AriaRole.Tab, new() { Name = "Asignaciones" }).ClickAsync();
		await page.GetByTestId("asignacion-nueva").ClickAsync();
		var selector = page.Locator(".mud-drawer--open input").First;
		await selector.FillAsync(lastName);
		await page.Locator(".mud-popover-open .mud-list-item").Filter(new() { HasText = lastName }).First.ClickAsync();
		await page.GetByLabel("% planificado").FillAsync("50");
		await page.GetByLabel("% vendido").FillAsync("50");
		await page.GetByTestId("asignacion-guardar").ClickAsync();
		await Expect(page.GetByTestId("asignaciones")).ToContainTextAsync(lastName);

		// The project shows up in the list as a card.
		await page.GotoAsync("/proyectos");
		await page.GetByPlaceholder("Buscar por código, nombre o cliente").FillAsync(code);
		await Expect(page.GetByTestId("proyecto-card").Filter(new() { HasText = code })).ToBeVisibleAsync();
	}
}
