using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Microsoft.EntityFrameworkCore;
using Quorum.Contracts.Security;
using Quorum.Model.Absences;
using Quorum.Model.Boards;
using Quorum.Testing;
using Quorum.UiE2E.Infrastructure;
using static Microsoft.Playwright.Assertions;

namespace Quorum.UiE2E.TimeTracking;

[Collection(UiCollection.Name)]
public class MyHoursUiTests(UiFixture fixture)
{
	// A past week without holidays.
	private const string Week = "2026-07-20";

	private static async Task LoginAsync(IPage page, string user)
	{
		await page.GotoAsync("/login");
		await page.Locator("#user").FillAsync(user);
		await page.Locator("#password").FillAsync(TestData.DefaultPassword);
		await page.GetByTestId("login-login").ClickAsync();
		await Expect(page).ToHaveURLAsync(new Regex("/$"));
	}

	[Fact]
	public async Task Collaborator_logs_the_week_with_the_keyboard_sends_it_and_the_manager_approves()
	{
		var (manager, managerUser) = await fixture.Api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.ProjectManager));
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
		await page.GotoAsync($"/hours?week={Week}");
		await Expect(page.GetByTestId("week-title")).ToContainTextAsync("20 al 26");

		// One click on "My tasks" adds the row.
		await page.GetByTestId("my-tasks").GetByText(title).ClickAsync();
		await Expect(page.GetByTestId("row-hours")).ToHaveCountAsync(1);

		// Keyboard: "1:30" + Tab, "8,5" + Enter (saved on change). Spanish shows and accepts the decimal comma.
		var monday = page.GetByTestId("cell-0-0");
		await monday.ClickAsync();
		await monday.FillAsync("1:30");
		await monday.PressAsync("Tab");
		await Expect(page.GetByTestId("cell-0-1")).ToBeFocusedAsync();
		await page.GetByTestId("cell-0-1").FillAsync("8,5");
		await page.GetByTestId("cell-0-1").PressAsync("Enter");
		await Expect(page.GetByTestId("total-week")).ToContainTextAsync("10");
		await Expect(page.GetByTestId("status-saved")).ToContainTextAsync("Guardado");
		await Expect(monday).ToHaveValueAsync("1,5");

		// Persisted.
		await page.ReloadAsync();
		await Expect(page.GetByTestId("cell-0-1")).ToHaveValueAsync("8,5");

		// Send the week.
		await page.GetByTestId("send-week").ClickAsync();
		await page.GetByTestId("confirm-accept").ClickAsync();
		await Expect(page.GetByText("Semana enviada para aprobar.")).ToBeVisibleAsync();
		await Expect(page.GetByTestId("cell-0-0")).ToHaveAttributeAsync("readonly", "");

		// The manager approves from Team.
		var managerPage = await fixture.NewPageAsync();
		await LoginAsync(managerPage, managerUser.UserName);
		await Expect(managerPage.GetByTestId("PendingHoursHome")).ToContainTextAsync(person.FirstName);
		await managerPage.GotoAsync("/team");
		var approvals = managerPage.GetByTestId("HourApprovals");
		await Expect(approvals.GetByText(person.FirstName + " Prueba")).ToBeVisibleAsync();
		await approvals.GetByTestId("approve-row").ClickAsync();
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
		await page.GotoAsync($"/hours?week={Week}");
		await page.GetByTestId("add-row").ClickAsync();
		await page.GetByTestId("row-project").ClickAsync();
		await page.Locator(".mud-popover-open .mud-list-item").First.ClickAsync();
		await page.GetByTestId("row-activity").ClickAsync();
		await page.Locator(".mud-popover-open .mud-list-item").Filter(new() { HasText = "Reunión" }).ClickAsync();
		await page.GetByTestId("row-add").ClickAsync();
		await Expect(page.GetByTestId("row-hours")).ToHaveCountAsync(1);

		var cell = page.GetByTestId("cell-0-2");
		await cell.FillAsync("1");
		await cell.PressAsync("Tab");
		var editor = page.GetByTestId("cell-editor");
		await Expect(editor).ToBeVisibleAsync();
		await editor.Locator("textarea").FillAsync("Planificación del sprint");
		await page.GetByTestId("cell-comment-save").ClickAsync();
		await Expect(editor).ToHaveCountAsync(0);
		await Expect(page.GetByTestId("total-week")).ToContainTextAsync("1");

		// The month view shows the hours of the day.
		await page.GetByTestId("view-month").ClickAsync();
		await Expect(page.GetByTestId("calendar-monthly")).ToContainTextAsync("Julio 2026");
	}

	[Fact]
	public async Task An_approved_absence_has_its_own_strip_and_is_not_added_to_the_worked_hours()
	{
		var (person, user) = await fixture.Api.WithDbAsync(db => TestData.PersonWithUserAsync(db));
		var project = await fixture.Api.WithDbAsync(db => TestData.ProjectAsync(db, null, person.Id));
		var monday = DateOnly.ParseExact(Week, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
		await fixture.Api.WithDbAsync(async db =>
		{
			// Tuesday on vacation (approved).
			var vacation = await db.Set<AbsenceType>().FirstAsync(t => t.Name == "Vacaciones");
			db.Add(new AbsenceRequest
			{
				PersonId = person.Id, AbsenceTypeId = vacation.Id, StartDate = monday.AddDays(1), EndDate = monday.AddDays(1), Days = 1,
				Status = AbsenceStatus.Approved,
			});
			await db.SaveChangesAsync();
		});

		var page = await fixture.NewPageAsync();
		await LoginAsync(page, user.UserName);
		await page.GotoAsync($"/hours?week={Week}");
		await page.GetByTestId("add-row").ClickAsync();
		await page.GetByTestId("row-project").ClickAsync();
		await page.Locator(".mud-popover-open .mud-list-item").Filter(new() { HasText = project.Code }).ClickAsync();
		await page.GetByTestId("row-add").ClickAsync();
		await Expect(page.GetByTestId("row-hours")).ToHaveCountAsync(1);

		// The vacation is a strip of its own, not a row of hours: 8 h on Tuesday, with the type.
		var strip = page.GetByTestId("row-absences");
		await Expect(strip).ToBeVisibleAsync();
		await Expect(page.GetByTestId("absence-day-1")).ToContainTextAsync("8 h");
		await Expect(page.GetByTestId("absence-day-1")).ToContainTextAsync("Vacaciones");
		await Expect(page.GetByTestId("total-absences")).ToHaveTextAsync("8 h");

		var monday0 = page.GetByTestId("cell-0-0");
		await monday0.FillAsync("8");
		await monday0.PressAsync("Tab");
		await Expect(page.GetByTestId("status-saved")).ToContainTextAsync("Guardado");

		// Worked 8 (the vacation is not added), absences 8, expected 32 (40 of workday minus the vacation), difference -24.
		var balance = page.GetByTestId("week-balance");
		await Expect(balance.GetByTestId("balance-worked")).ToContainTextAsync("8 h");
		await Expect(balance.GetByTestId("balance-absence")).ToContainTextAsync("8 h");
		await Expect(balance.GetByTestId("balance-expected")).ToContainTextAsync("32 h");
		await Expect(balance.GetByTestId("balance-difference")).ToContainTextAsync("-24 h");
		await Expect(balance.GetByTestId("balance-difference")).ToContainTextAsync("Faltante");
		await Expect(page.GetByTestId("total-week")).ToContainTextAsync("8/32");
		// Tuesday expects nothing: its total has no "/8".
		await Expect(page.GetByTestId("total-day-1")).ToHaveTextAsync("0");
	}
}
