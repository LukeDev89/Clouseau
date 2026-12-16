using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Quorum.Contracts.Security;
using Quorum.Testing;
using Quorum.UiE2E.Infrastructure;
using static Microsoft.Playwright.Assertions;

namespace Quorum.UiE2E.Communication;

[Collection(UiCollection.Name)]
public class WallTests(UiFixture fixture)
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
	public async Task Collaborator_posts_markdown_comments_and_reacts_on_the_wall()
	{
		var userName = TestData.Unique("muro");
		await fixture.Api.WithDbAsync(async db =>
		{
			var user = await TestData.UserAsync(db, userName, roles: QuorumPermissions.Roles.Collaborator);
			user.DisplayName = "Mora Muro";
			await db.SaveChangesAsync();
		});

		var page = await fixture.NewPageAsync();
		await SignInAsync(page, userName);

		// The home page shows the wall summary.
		await Expect(page.GetByTestId("WallHome")).ToBeVisibleAsync();

		await page.GotoAsync("/wall");
		await Expect(page.GetByTestId("wall-channel-title")).ToHaveTextAsync("Todo lo mío");
		await Expect(page.GetByTestId("wall-channel").First).ToBeVisibleAsync();

		// Publish with markdown: the bold text is rendered, the script is not.
		var marker = TestData.Unique("hola");
		await page.Locator("#wall-body").FillAsync($"**{marker}** desde la prueba <script>alert(1)</script>");
		await page.GetByTestId("wall-publish").ClickAsync();

		var post = page.GetByTestId("wall-post").Filter(new() { HasText = marker });
		await Expect(post).ToBeVisibleAsync();
		await Expect(post.Locator("strong")).ToHaveTextAsync(marker);
		await Expect(post.Locator("script")).ToHaveCountAsync(0);
		await Expect(post).ToContainTextAsync("General");

		// Comment.
		await post.GetByTestId("wall-comentar").ClickAsync();
		var comments = post.GetByTestId("wall-comments");
		await comments.Locator("textarea").Last.FillAsync("Primer comentario");
		await comments.GetByTestId("wall-comment-send").ClickAsync();
		await Expect(comments.GetByTestId("wall-comment")).ToContainTextAsync("Primer comentario");
		await Expect(post.GetByTestId("wall-comentar")).ToContainTextAsync("1");

		// React with the first quick emoji.
		await post.Locator(".q-post-foot").GetByTestId("wall-reaccion-add").ClickAsync();
		await page.GetByTestId("wall-emoji-👍").ClickAsync();
		await Expect(post.Locator(".q-post-foot .q-reaction.mine")).ToContainTextAsync("1");

		// The post is in the General channel too.
		await page.GetByTestId("wall-channel").Filter(new() { HasText = "General" }).ClickAsync();
		await Expect(page).ToHaveURLAsync(new Regex("channel="));
		await Expect(page.GetByTestId("wall-channel-title")).ToHaveTextAsync("General");
		await Expect(page.GetByTestId("wall-post").Filter(new() { HasText = marker })).ToBeVisibleAsync();

		// Notification preferences.
		await page.GotoAsync("/profile/notifications");
		await Expect(page.GetByTestId("preferences-table")).ToContainTextAsync("Menciones");
		await page.GetByTestId("preferences-save").ClickAsync();
		await Expect(page.GetByText("Guardado")).ToBeVisibleAsync();
	}
}
