using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Quorum.Contracts.Security;
using Quorum.Testing;
using Quorum.UiE2E.Infrastructure;
using static Microsoft.Playwright.Assertions;

namespace Quorum.UiE2E.Inventory;

[Collection(UiCollection.Name)]
public class InventoryUiTests(UiFixture fixture)
{
	private static async Task SignInAsync(IPage page, string user)
	{
		await page.GotoAsync("/login");
		await page.Locator("#user").FillAsync(user);
		await page.Locator("#password").FillAsync(TestData.DefaultPassword);
		await page.GetByTestId("login-login").ClickAsync();
		await Expect(page).ToHaveURLAsync(new Regex("/$"));
	}

	/// <summary>Client side navigation: keeps the session of the running app instead of booting it again.</summary>
	private static Task NavigateAsync(IPage page, string path) => page.EvaluateAsync("path => Blazor.navigateTo(path)", path);

	[Fact]
	public async Task Hr_creates_an_asset_assigns_it_and_the_person_sees_it_in_my_equipment()
	{
		var (_, hrUser) = await fixture.Api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.HumanResources));
		var (person, personUser) = await fixture.Api.WithDbAsync(db => TestData.PersonWithUserAsync(db));
		var code = TestData.Unique("NB").ToUpperInvariant();

		var page = await fixture.NewPageAsync();
		await SignInAsync(page, hrUser.UserName);

		// New asset from the inventory list.
		await NavigateAsync(page, "/inventory");
		await page.GetByTestId("asset-new").ClickAsync();
		await page.Locator("#asset-code").FillAsync(code);
		await page.Locator("#asset-brand").FillAsync("Lenovo");
		await page.Locator("#asset-model").FillAsync("ThinkPad T14");
		await page.GetByTestId("asset-save").ClickAsync();

		// Asset sheet: available, then assigned to the person.
		await Expect(page).ToHaveURLAsync(new Regex("/inventory/assets/"));
		await Expect(page.GetByTestId("asset-status")).ToContainTextAsync("Disponible");
		await page.GetByTestId("asset-assign").ClickAsync();
		var selector = page.GetByLabel("Persona", new() { Exact = true });
		await selector.FillAsync(person.FirstName);
		await page.Locator(".mud-popover-open .mud-list-item").Filter(new() { HasText = person.FirstName }).First.ClickAsync();
		await page.GetByTestId("asset-assign-confirm").ClickAsync();

		await Expect(page.GetByTestId("asset-holder")).ToContainTextAsync(person.FirstName);
		await Expect(page.GetByTestId("asset-status")).ToContainTextAsync("Asignado");
		await Expect(page.GetByTestId("asset-event").First).ToContainTextAsync(person.FirstName);
		await Expect(page.GetByTestId("asset-event")).ToHaveCountAsync(2);

		// The person sees it in "Mis teams" without inventory permissions.
		var personPage = await fixture.NewPageAsync();
		await SignInAsync(personPage, personUser.UserName);
		await NavigateAsync(personPage, "/inventory/my-equipment");
		await Expect(personPage.GetByTestId("my-asset")).ToContainTextAsync(code);
	}
}
