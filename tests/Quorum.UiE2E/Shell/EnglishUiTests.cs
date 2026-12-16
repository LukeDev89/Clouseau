using System.Text.RegularExpressions;
using Quorum.Contracts.Security;
using Quorum.Model.Boards;
using Quorum.Testing;
using Quorum.UiE2E.Infrastructure;
using static Microsoft.Playwright.Assertions;

namespace Quorum.UiE2E.Shell;

/// <summary>
/// The web in English (en-US) with a browser in Spanish: login, My hours with the decimal point and the errors in English (the web sends
/// Accept-Language with the chosen language and the API answers the texts in it).
/// </summary>
[Collection(UiCollection.Name)]
public class EnglishUiTests(UiFixture fixture)
{
	// A past week without holidays.
	private const string Week = "2026-07-20";

	[Fact]
	public async Task In_english_login_my_hours_and_errors_use_english_texts_and_the_decimal_point()
	{
		var (manager, _) = await fixture.Api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.ProjectManager));
		var (person, user) = await fixture.Api.WithDbAsync(db => TestData.PersonWithUserAsync(db, manager.Id));
		var project = await fixture.Api.WithDbAsync(db => TestData.ProjectAsync(db, manager.Id, person.Id));
		var title = TestData.Unique("Login screen");
		await fixture.Api.WithDbAsync(async db =>
		{
			db.Add(new WorkItem
			{
				ProjectId = project.Id,
				Source = WorkItemSource.Jira,
				ExternalKey = "QR-88",
				Title = title,
				StateCategory = StateCategory.InProgress,
				AssigneePersonId = person.Id,
				SprintName = "Sprint 9",
				SprintStart = new DateOnly(2026, 1, 1),
				SprintEnd = new DateOnly(2030, 1, 1),
			});
			await db.SaveChangesAsync();
		});

		// The browser is in Spanish (es-AR); the user chose English.
		var page = await fixture.NewPageAsync();
		await page.GotoAsync("/login");
		await page.EvaluateAsync("() => localStorage.setItem('Quorum_lang', 'en')");
		await page.ReloadAsync();
		await Expect(page.GetByTestId("login-login")).ToContainTextAsync("Sign in");

		// A rejected login: the API answers in English because the web sends the chosen language.
		await page.Locator("#user").FillAsync(user.UserName);
		await page.Locator("#password").FillAsync("not-the-password-1");
		var rejected = page.WaitForResponseAsync(r => r.Url.EndsWith("/api/auth/login", StringComparison.OrdinalIgnoreCase));
		await page.GetByTestId("login-login").ClickAsync();
		var response = await rejected;
		Assert.Equal(401, response.Status);
		Assert.StartsWith("en-US", await response.Request.HeaderValueAsync("accept-language"));
		Assert.Contains("Wrong user name or password. 4 attempts left.", await response.TextAsync());
		await Expect(page.GetByTestId("login-error")).ToHaveTextAsync("Wrong user name or password. 4 attempts left.");

		await page.Locator("#password").FillAsync(TestData.DefaultPassword);
		await page.GetByTestId("login-login").ClickAsync();
		await Expect(page).ToHaveURLAsync(new Regex("/$"));

		// My hours: English dates and the decimal point.
		await page.GotoAsync($"/hours?week={Week}");
		await Expect(page.GetByTestId("week-title")).ToContainTextAsync("20 to 26 Jul 2026");
		await page.GetByTestId("my-tasks").GetByText(title).ClickAsync();
		await Expect(page.GetByTestId("row-hours")).ToHaveCountAsync(1);
		var monday = page.GetByTestId("cell-0-0");
		await monday.ClickAsync();
		await monday.FillAsync("1:30");
		await monday.PressAsync("Tab");
		await page.GetByTestId("cell-0-1").FillAsync("8.5");
		await page.GetByTestId("cell-0-1").PressAsync("Enter");
		await Expect(page.GetByTestId("total-week")).ToContainTextAsync("10");
		await Expect(page.GetByTestId("status-saved")).ToContainTextAsync("Saved");
		await Expect(monday).ToHaveValueAsync("1.5");
		await page.ReloadAsync();
		await Expect(page.GetByTestId("cell-0-1")).ToHaveValueAsync("8.5");

		// A validation error, in English.
		var tuesday = page.GetByTestId("cell-0-2");
		await tuesday.ClickAsync();
		await tuesday.FillAsync("0.1");
		await tuesday.PressAsync("Enter");
		await Expect(page.GetByText("Hours go from 0.25 to 24, in quarters of an hour (0.25).")).ToBeVisibleAsync();
	}
}
