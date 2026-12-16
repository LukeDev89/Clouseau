using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Quorum.Contracts.Seguridad;
using Quorum.Testing;
using Quorum.UiE2E.Infraestructura;
using static Microsoft.Playwright.Assertions;

namespace Quorum.UiE2E.Comunicacion;

[Collection(UiCollection.Name)]
public class WallTests(UiFixture fixture)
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
	public async Task Collaborator_posts_markdown_comments_and_reacts_on_the_wall()
	{
		var userName = TestData.Unique("muro");
		await fixture.Api.WithDbAsync(async db =>
		{
			var user = await TestData.UserAsync(db, userName, roles: QuorumPermissions.Roles.Colaborador);
			user.DisplayName = "Mora Muro";
			await db.SaveChangesAsync();
		});

		var page = await fixture.NewPageAsync();
		await SignInAsync(page, userName);

		// The home page shows the wall summary.
		await Expect(page.GetByTestId("MuroInicio")).ToBeVisibleAsync();

		await page.GotoAsync("/muro");
		await Expect(page.GetByTestId("muro-canal-titulo")).ToHaveTextAsync("Todo lo mío");
		await Expect(page.GetByTestId("muro-canal").First).ToBeVisibleAsync();

		// Publish with markdown: the bold text is rendered, the script is not.
		var marker = TestData.Unique("hola");
		await page.Locator("#muro-cuerpo").FillAsync($"**{marker}** desde la prueba <script>alert(1)</script>");
		await page.GetByTestId("muro-publicar").ClickAsync();

		var post = page.GetByTestId("muro-post").Filter(new() { HasText = marker });
		await Expect(post).ToBeVisibleAsync();
		await Expect(post.Locator("strong")).ToHaveTextAsync(marker);
		await Expect(post.Locator("script")).ToHaveCountAsync(0);
		await Expect(post).ToContainTextAsync("General");

		// Comment.
		await post.GetByTestId("muro-comentar").ClickAsync();
		var comments = post.GetByTestId("muro-comentarios");
		await comments.Locator("textarea").Last.FillAsync("Primer comentario");
		await comments.GetByTestId("muro-comentario-enviar").ClickAsync();
		await Expect(comments.GetByTestId("muro-comentario")).ToContainTextAsync("Primer comentario");
		await Expect(post.GetByTestId("muro-comentar")).ToContainTextAsync("1");

		// React with the first quick emoji.
		await post.Locator(".q-post-foot").GetByTestId("muro-reaccion-agregar").ClickAsync();
		await page.GetByTestId("muro-emoji-👍").ClickAsync();
		await Expect(post.Locator(".q-post-foot .q-reaction.mine")).ToContainTextAsync("1");

		// The post is in the General channel too.
		await page.GetByTestId("muro-canal").Filter(new() { HasText = "General" }).ClickAsync();
		await Expect(page).ToHaveURLAsync(new Regex("canal="));
		await Expect(page.GetByTestId("muro-canal-titulo")).ToHaveTextAsync("General");
		await Expect(page.GetByTestId("muro-post").Filter(new() { HasText = marker })).ToBeVisibleAsync();

		// Notification preferences.
		await page.GotoAsync("/perfil/notificaciones");
		await Expect(page.GetByTestId("preferencias-tabla")).ToContainTextAsync("Menciones");
		await page.GetByTestId("preferencias-guardar").ClickAsync();
		await Expect(page.GetByText("Guardado")).ToBeVisibleAsync();
	}
}
