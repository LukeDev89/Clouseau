using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Quorum.Contracts.Security;
using Quorum.Testing;
using Quorum.UiE2E.Infrastructure;
using static Microsoft.Playwright.Assertions;

namespace Quorum.UiE2E.People;

/// <summary>
/// A person is not a user: whoever manages users gives access from the person (right after creating it or from its card). Without a mail
/// server the generated password is shown once to the administrator, and the new user signs in with it and chooses its own.
/// </summary>
[Collection(UiCollection.Name)]
public class PersonAccessUiTests(UiFixture fixture)
{
	private static async Task SignInAsync(IPage page, string user, string password)
	{
		await page.GotoAsync("/login");
		await page.Locator("#user").FillAsync(user);
		await page.Locator("#password").FillAsync(password);
		await page.GetByTestId("login-login").ClickAsync();
	}

	[Fact]
	public async Task New_person_gets_access_and_signs_in_with_the_generated_password()
	{
		var admin = await fixture.Api.WithDbAsync(async db =>
		{
			await TestData.JobRoleAsync(db);
			return await TestData.UserAsync(db, roles: QuorumPermissions.Roles.Administrator);
		});
		var lastName = TestData.Unique("Acceso");
		var expectedUser = UserNameSuggestion.From("Lía", lastName);
		var page = await fixture.NewPageAsync();
		await SignInAsync(page, admin.UserName, TestData.DefaultPassword);
		await Expect(page).ToHaveURLAsync(new Regex("/$"));

		// New person: saving it offers to give access.
		await page.GotoAsync("/people");
		await page.GetByTestId("person-new").ClickAsync();
		await page.Locator("#person-name").FillAsync("Lía");
		await page.Locator("#person-last-name").FillAsync(lastName);
		await page.Locator("#person-mail").FillAsync($"{lastName.ToLowerInvariant()}@quorum.test");
		await page.GetByTestId("person-save").ClickAsync();
		await page.GetByTestId("confirm-accept").ClickAsync();
		await Expect(page).ToHaveURLAsync(new Regex("/people/[0-9a-f-]{36}$"));

		// The access drawer comes filled in: suggested user name, name, mail and the Collaborator role.
		await Expect(page.Locator("#access-user-name")).ToHaveValueAsync(expectedUser);
		await Expect(page.Locator("#access-display")).ToHaveValueAsync($"Lía {lastName}");
		await Expect(page.Locator("#access-mail")).ToHaveValueAsync($"{lastName.ToLowerInvariant()}@quorum.test");
		await Expect(page.GetByTestId("access-roles")).ToHaveValueAsync("Colaborador");

		// Without a mail server the password is shown (once) to the administrator.
		fixture.Api.Mail.Configured = false;
		string password;
		try
		{
			await page.GetByTestId("access-save").ClickAsync();
			await Expect(page.GetByTestId("generated-password-dialog")).ToBeVisibleAsync();
			await Expect(page.Locator("#generated-user")).ToHaveValueAsync(expectedUser);
			password = await page.Locator("#generated-password").InputValueAsync();
			Assert.False(string.IsNullOrWhiteSpace(password));
			await page.GetByTestId("generated-password-close").ClickAsync();
		}
		finally
		{
			fixture.Api.Mail.Configured = true;
		}

		// The card now shows the linked user (and resetting the password instead of giving access).
		await page.GetByRole(AriaRole.Tab, new() { Name = "Usuario" }).ClickAsync();
		await Expect(page.GetByTestId("person-linked-user")).ToContainTextAsync(expectedUser);
		await Expect(page.GetByTestId("person-reset-password")).ToBeVisibleAsync();
		await Expect(page.GetByTestId("person-grant-access")).ToHaveCountAsync(0);

		// The new user signs in with it, has to choose its own password and lands with "my hours".
		var user = await fixture.NewPageAsync();
		await SignInAsync(user, expectedUser, password);
		await Expect(user).ToHaveURLAsync(new Regex("/change-password"));
		await user.Locator("#actual").FillAsync(password);
		await user.Locator("#new").FillAsync("Propia2026lia");
		await user.Locator("#repeat").FillAsync("Propia2026lia");
		await user.GetByTestId("change-save").ClickAsync();
		await Expect(user).ToHaveURLAsync(new Regex("/$"));
		var myHours = user.Locator("nav.q-nav a[href='/hours']");
		await Expect(myHours).ToContainTextAsync("Mis horas");
		await myHours.ClickAsync();
		await Expect(user).ToHaveURLAsync(new Regex("/hours$"));
		await Expect(user.Locator(".q-topbar-title")).ToContainTextAsync("Mis horas");
	}
}
