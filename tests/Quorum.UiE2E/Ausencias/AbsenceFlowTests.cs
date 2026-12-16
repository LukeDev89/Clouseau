using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Quorum.Contracts.Seguridad;
using Quorum.Model.Ausencias;
using Quorum.Testing;
using Quorum.UiE2E.Infraestructura;
using static Microsoft.Playwright.Assertions;

namespace Quorum.UiE2E.Ausencias;

[Collection(UiCollection.Name)]
public class AbsenceFlowTests(UiFixture fixture)
{
	private static async Task LoginAsync(IPage page, string user)
	{
		await page.GotoAsync("/login");
		await page.Locator("#usuario").FillAsync(user);
		await page.Locator("#contrasena").FillAsync(TestData.DefaultPassword);
		await page.GetByTestId("login-ingresar").ClickAsync();
		await Expect(page).ToHaveURLAsync(new Regex("/$"));
	}

	/// <summary>Types a date in an editable MudDatePicker (dd/MM/yyyy) and closes its calendar.</summary>
	private static async Task TypeDateAsync(IPage page, string selector, string date)
	{
		var input = page.Locator(selector);
		await input.ClickAsync();
		await input.PressAsync("Control+A");
		await input.PressSequentiallyAsync(date);
		await input.PressAsync("Enter");
		// Clicking outside closes the calendar popover without touching the value.
		await page.Locator(".q-drawer-header").ClickAsync();
	}

	[Fact]
	public async Task A_collaborator_requests_time_off_and_the_manager_approves_it()
	{
		var typeName = TestData.Unique("Estudio");
		var (managerUser, user) = await fixture.Api.WithDbAsync(async db =>
		{
			var (manager, managerUser) = await TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.GestorDeProyectos);
			var (_, user) = await TestData.PersonWithUserAsync(db, manager.Id);
			db.Add(new AbsenceType { Name = typeName, CountsWorkingDaysOnly = true, AllowHalfDay = true, Color = "#10B981", HelperMessage = "Avisale a tu equipo." });
			await db.SaveChangesAsync();
			return (managerUser, user);
		});

		// The collaborator asks for Monday to Wednesday of a week without holidays.
		var page = await fixture.NewPageAsync();
		await LoginAsync(page, user.UserName);
		await page.GotoAsync("/ausencias");
		await page.GetByTestId("ausencia-nueva").ClickAsync();
		await page.GetByTestId("ausencia-tipo").ClickAsync();
		await page.Locator(".mud-popover-open .mud-list-item").Filter(new() { HasText = typeName }).ClickAsync();
		await Expect(page.GetByTestId("ausencia-ayuda")).ToContainTextAsync("Avisale a tu equipo.");

		await TypeDateAsync(page, "#ausencia-desde", "06/03/2028");
		await Expect(page.GetByTestId("ausencia-dias")).ToHaveTextAsync("1");
		await TypeDateAsync(page, "#ausencia-hasta", "08/03/2028");
		await Expect(page.GetByTestId("ausencia-dias")).ToHaveTextAsync("3");

		await page.GetByTestId("ausencia-enviar").ClickAsync();
		var row = page.Locator("tr").Filter(new() { HasText = typeName });
		await Expect(row).ToContainTextAsync("Pendiente");

		// The manager approves it from the approvals tab.
		var managerPage = await fixture.NewPageAsync();
		await LoginAsync(managerPage, managerUser.UserName);
		await Expect(managerPage.GetByTestId("PendientesAusenciasInicio")).ToBeVisibleAsync();
		await managerPage.GotoAsync("/ausencias?tab=aprobaciones");
		var pending = managerPage.Locator("tr").Filter(new() { HasText = typeName });
		await pending.GetByTestId("aprobaciones-aprobar-fila").ClickAsync();
		await managerPage.Locator("#decision-comentario").FillAsync("Que te vaya bien");
		await managerPage.GetByTestId("decision-confirmar").ClickAsync();
		await Expect(managerPage.Locator("tr").Filter(new() { HasText = typeName })).ToHaveCountAsync(0);

		// The collaborator sees it approved and in the team calendar.
		await page.ReloadAsync();
		await Expect(page.Locator("tr").Filter(new() { HasText = typeName })).ToContainTextAsync("Aprobada");
		await page.GetByRole(AriaRole.Tab, new() { Name = "Calendario del equipo" }).ClickAsync();
		await Expect(page.GetByTestId("calendario-equipo")).ToBeVisibleAsync();
	}

	[Fact]
	public async Task Hr_imports_holidays_and_loads_balances()
	{
		var hr = await fixture.Api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.Rrhh));
		var page = await fixture.NewPageAsync();
		await LoginAsync(page, hr.User.UserName);

		await page.GotoAsync("/configuracion/feriados");
		while (await page.GetByTestId("feriados-anio").InnerTextAsync() != "2028")
			await page.GetByTestId("feriados-siguiente").ClickAsync();
		await page.GetByTestId("feriados-importar").ClickAsync();
		await Expect(page.GetByRole(AriaRole.Cell, new() { Name = "Carnaval" }).First).ToBeVisibleAsync();

		await page.GotoAsync("/configuracion/tipos-ausencia");
		await Expect(page.GetByRole(AriaRole.Cell, new() { Name = "Vacaciones" })).ToBeVisibleAsync();
		await page.GetByRole(AriaRole.Tab, new() { Name = "Saldos" }).ClickAsync();
		await page.GetByTestId("saldos-carga").ClickAsync();
		await page.GetByTestId("carga-confirmar").ClickAsync();
		await Expect(page.GetByText(new Regex("saldos creados"))).ToBeVisibleAsync();
	}
}
