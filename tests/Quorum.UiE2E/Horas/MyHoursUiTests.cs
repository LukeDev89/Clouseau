using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Quorum.Contracts.Seguridad;
using Quorum.Model.Tableros;
using Quorum.Testing;
using Quorum.UiE2E.Infraestructura;
using static Microsoft.Playwright.Assertions;

namespace Quorum.UiE2E.Horas;

[Collection(UiCollection.Name)]
public class MyHoursUiTests(UiFixture fixture)
{
	// A past week without holidays.
	private const string Week = "2026-07-20";

	private static async Task LoginAsync(IPage page, string user)
	{
		await page.GotoAsync("/login");
		await page.Locator("#usuario").FillAsync(user);
		await page.Locator("#contrasena").FillAsync(TestData.DefaultPassword);
		await page.GetByTestId("login-ingresar").ClickAsync();
		await Expect(page).ToHaveURLAsync(new Regex("/$"));
	}

	[Fact]
	public async Task Collaborator_logs_the_week_with_the_keyboard_sends_it_and_the_manager_approves()
	{
		var (manager, managerUser) = await fixture.Api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.GestorDeProyectos));
		var (person, user) = await fixture.Api.WithDbAsync(db => TestData.PersonWithUserAsync(db, manager.Id));
		var project = await fixture.Api.WithDbAsync(db => TestData.ProjectAsync(db, manager.Id, person.Id));
		var title = TestData.Unique("Pantalla de login");
		await fixture.Api.WithDbAsync(async db =>
		{
			db.Add(new WorkItem
			{
				ProjectId = project.Id,
				Source = WorkItemSource.Jira,
				ExternalKey = "QR-77",
				Title = title,
				StateCategory = StateCategory.InProgress,
				AssigneePersonId = person.Id,
				SprintName = "Sprint 9",
				SprintStart = new DateOnly(2026, 1, 1),
				SprintEnd = new DateOnly(2030, 1, 1),
			});
			await db.SaveChangesAsync();
		});

		var page = await fixture.NewPageAsync();
		await LoginAsync(page, user.UserName);
		await page.GotoAsync($"/horas?semana={Week}");
		await Expect(page.GetByTestId("semana-titulo")).ToContainTextAsync("20 al 26");

		// One click on "My tasks" adds the row.
		await page.GetByTestId("mis-tareas").GetByText(title).ClickAsync();
		await Expect(page.GetByTestId("fila-horas")).ToHaveCountAsync(1);

		// Keyboard: "1:30" + Tab, "8" + Enter (saved on change).
		var monday = page.GetByTestId("celda-0-0");
		await monday.ClickAsync();
		await monday.FillAsync("1:30");
		await monday.PressAsync("Tab");
		await Expect(page.GetByTestId("celda-0-1")).ToBeFocusedAsync();
		await page.GetByTestId("celda-0-1").FillAsync("8");
		await page.GetByTestId("celda-0-1").PressAsync("Enter");
		await Expect(page.GetByTestId("total-semana")).ToContainTextAsync("9.5");
		await Expect(page.GetByTestId("estado-guardado")).ToContainTextAsync("Guardado");
		await Expect(monday).ToHaveValueAsync("1.5");

		// Persisted.
		await page.ReloadAsync();
		await Expect(page.GetByTestId("celda-0-1")).ToHaveValueAsync("8");

		// Send the week.
		await page.GetByTestId("enviar-semana").ClickAsync();
		await page.GetByTestId("confirmar-aceptar").ClickAsync();
		await Expect(page.GetByText("Semana enviada para aprobar.")).ToBeVisibleAsync();
		await Expect(page.GetByTestId("celda-0-0")).ToHaveAttributeAsync("readonly", "");

		// The manager approves from Equipo.
		var managerPage = await fixture.NewPageAsync();
		await LoginAsync(managerPage, managerUser.UserName);
		await Expect(managerPage.GetByTestId("PendientesHorasInicio")).ToContainTextAsync(person.FirstName);
		await managerPage.GotoAsync("/equipo");
		var approvals = managerPage.GetByTestId("AprobacionesHoras");
		await Expect(approvals.GetByText(person.FirstName + " Prueba")).ToBeVisibleAsync();
		await approvals.GetByTestId("aprobar-fila").ClickAsync();
		await Expect(managerPage.GetByText("Semana aprobada.")).ToBeVisibleAsync();

		await page.ReloadAsync();
		await Expect(page.GetByText("Aprobada por")).ToBeVisibleAsync();
	}

	[Fact]
	public async Task Activity_that_requires_comment_opens_the_comment_of_the_cell()
	{
		var (person, user) = await fixture.Api.WithDbAsync(db => TestData.PersonWithUserAsync(db));
		await fixture.Api.WithDbAsync(db => TestData.ProjectAsync(db, null, person.Id));

		var page = await fixture.NewPageAsync();
		await LoginAsync(page, user.UserName);
		await page.GotoAsync($"/horas?semana={Week}");
		await page.GetByTestId("agregar-fila").ClickAsync();
		await page.GetByTestId("fila-proyecto").ClickAsync();
		await page.Locator(".mud-popover-open .mud-list-item").First.ClickAsync();
		await page.GetByTestId("fila-actividad").ClickAsync();
		await page.Locator(".mud-popover-open .mud-list-item").Filter(new() { HasText = "Reunión" }).ClickAsync();
		await page.GetByTestId("fila-agregar").ClickAsync();
		await Expect(page.GetByTestId("fila-horas")).ToHaveCountAsync(1);

		var cell = page.GetByTestId("celda-0-2");
		await cell.FillAsync("1");
		await cell.PressAsync("Tab");
		var editor = page.GetByTestId("celda-editor");
		await Expect(editor).ToBeVisibleAsync();
		await editor.Locator("textarea").FillAsync("Planificación del sprint");
		await page.GetByTestId("celda-comentario-guardar").ClickAsync();
		await Expect(editor).ToHaveCountAsync(0);
		await Expect(page.GetByTestId("total-semana")).ToContainTextAsync("1");

		// The month view shows the hours of the day.
		await page.GetByTestId("vista-mes").ClickAsync();
		await Expect(page.GetByTestId("calendario-mensual")).ToContainTextAsync("Julio 2026");
	}
}
