using System.Text.RegularExpressions;
using Quorum.UiE2E.Infrastructure;
using static Microsoft.Playwright.Assertions;

namespace Quorum.UiE2E.Shell;

/// <summary>
/// Login with the API run as in Visual Studio (Debug + Development + license bypass, web from the Debug build). It covers the failure where
/// the Debug WebAssembly bundle kept the runtime-async Refit (stale webcil) and every API call ended in InvalidProgramException
/// ("Ocurrió un error inesperado" without the login ever reaching the API). Since SDK 1.24.2 the development bypass hands out a local
/// device challenge: the login goes signed and the API does not log that Bassline did not deliver the challenge.
/// </summary>
[Collection(DevelopmentRunCollection.Name)]
public class DevelopmentRunTests(DevelopmentRunFixture fixture)
{
	[Fact]
	public async Task Login_works_with_the_api_run_in_development_with_the_license_bypass()
	{
		var page = await fixture.NewPageAsync();
		var errors = new List<string>();
		page.Console += (_, m) =>
		{
			if (m.Type == "error")
				errors.Add(m.Text);
		};

		await page.GotoAsync("/login", new() { Timeout = 180_000 });
		await page.Locator("#user").WaitForAsync(new() { Timeout = 180_000 });
		await page.Locator("#user").FillAsync(DevelopmentRunFixture.AdminUserName);
		await page.Locator("#password").FillAsync(DevelopmentRunFixture.AdminPassword);
		var challenges = new List<int>();
		page.Response += (_, r) =>
		{
			if (r.Url.Contains("device-challenge", StringComparison.OrdinalIgnoreCase))
				lock (challenges)
					challenges.Add(r.Status);
		};
		var login = page.WaitForResponseAsync(r => r.Url.EndsWith("/api/auth/login", StringComparison.OrdinalIgnoreCase));
		await page.GetByTestId("login-login").ClickAsync();

		var response = await login;
		Assert.True(response.Ok, $"Login answered {response.Status}.{Environment.NewLine}{fixture.ApiOutput()}");
		// The seeded administrator must change the initial password: the shell takes him there.
		await Expect(page).ToHaveURLAsync(new Regex("/change-password"));
		Assert.DoesNotContain(errors, e => e.Contains("InvalidProgramException", StringComparison.Ordinal));

		// Signed login: the device challenge is answered locally (no 503) and the login carries the device signature.
		lock (challenges)
		{
			Assert.NotEmpty(challenges);
			Assert.All(challenges, status => Assert.Equal(200, status));
		}
		var headers = await response.Request.AllHeadersAsync();
		Assert.True(headers.ContainsKey("x-bassline-device-signature"), $"The login was not signed: {string.Join(", ", headers.Keys)}");
		Assert.DoesNotContain(fixture.ApiLines(), l => l.Contains("desafío de dispositivo", StringComparison.OrdinalIgnoreCase)
			|| (l.Contains("WRN", StringComparison.Ordinal) && l.Contains("challenge", StringComparison.OrdinalIgnoreCase)));
	}
}
