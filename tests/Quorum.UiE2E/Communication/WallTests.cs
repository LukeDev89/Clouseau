using System.Text.RegularExpressions;
using ClosedXML.Excel;
using Microsoft.Playwright;
using Quorum.Contracts.Security;
using Quorum.Persistence.Context;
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

	private async Task<IPage> PageAsync(string user)
	{
		var page = await fixture.NewPageAsync();
		await SignInAsync(page, user);
		return page;
	}

	/// <summary>Person with a user of the given name and role.</summary>
	private static async Task<Guid> PersonAsync(QuorumDbContext db, string userName, string role)
	{
		var person = await TestData.PersonAsync(db);
		await TestData.UserAsync(db, userName, person.Id, roles: role);
		return person.Id;
	}

	[Fact]
	public async Task Hr_publishes_a_pinned_announcement_with_a_form_people_comment_and_answer_and_hr_exports_it()
	{
		var hrName = TestData.Unique("rrhh");
		var collaboratorName = TestData.Unique("colab");
		await fixture.Api.WithDbAsync(async db =>
		{
			await PersonAsync(db, hrName, QuorumPermissions.Roles.HumanResources);
			await PersonAsync(db, collaboratorName, QuorumPermissions.Roles.Collaborator);
		});

		// HR writes the announcement with a form and pins it.
		var hr = await PageAsync(hrName);
		await hr.GotoAsync("/wall");
		await Expect(hr.GetByTestId("wall-channel-title")).ToHaveTextAsync("Todo");
		await hr.GetByTestId("wall-channel").Filter(new() { HasText = "Anuncios de RRHH" }).ClickAsync();
		await Expect(hr.GetByTestId("wall-channel-title")).ToHaveTextAsync("Anuncios de RRHH");
		var marker = TestData.Unique("fiesta");
		await hr.Locator("#wall-body").FillAsync($"**{marker}**: confirmá si venís <script>alert(1)</script>");
		await hr.GetByTestId("wall-form-toggle").ClickAsync();
		await hr.Locator("#wall-question-text-0").FillAsync("¿Venís a la fiesta?");
		await hr.GetByTestId("wall-question-kind-0-SingleChoice").ClickAsync();
		await hr.Locator("#wall-question-options-0").FillAsync("Sí\nNo");
		await hr.GetByTestId("wall-form-add").ClickAsync();
		await hr.Locator("#wall-question-text-1").FillAsync("¿Alguna restricción alimentaria?");
		await hr.GetByTestId("wall-composer").GetByText("Fijar arriba").ClickAsync();
		await hr.GetByTestId("wall-publish").ClickAsync();

		var pinned = hr.GetByTestId("wall-pinned").GetByTestId("wall-post").Filter(new() { HasText = marker });
		await Expect(pinned).ToBeVisibleAsync();
		await Expect(pinned.Locator("strong").First).ToHaveTextAsync(marker);
		await Expect(pinned.Locator("script")).ToHaveCountAsync(0);
		await Expect(pinned.GetByTestId("wall-form")).ToContainTextAsync("¿Venís a la fiesta?");

		// The collaborator sees it pinned on top, comments and answers the form (and can change the answer).
		var collaborator = await PageAsync(collaboratorName);
		await collaborator.GotoAsync("/wall");
		var post = collaborator.GetByTestId("wall-pinned").GetByTestId("wall-post").Filter(new() { HasText = marker });
		await Expect(post).ToBeVisibleAsync();
		await Expect(collaborator.GetByTestId("wall-composer")).ToHaveCountAsync(0);
		await Expect(post.GetByTestId("wall-post-menu")).ToHaveCountAsync(0);

		await post.GetByTestId("wall-comentar").ClickAsync();
		var comments = post.GetByTestId("wall-comments");
		await comments.Locator("textarea").Last.FillAsync("¿Se puede ir con acompañante?");
		await comments.GetByTestId("wall-comment-send").ClickAsync();
		await Expect(comments.GetByTestId("wall-comment")).ToContainTextAsync("¿Se puede ir con acompañante?");

		var form = post.GetByTestId("wall-form");
		await form.GetByText("No", new() { Exact = true }).ClickAsync();
		await form.Locator("#wall-answer-1").FillAsync("Vegetariana");
		await form.GetByTestId("wall-form-submit").ClickAsync();
		await Expect(form.GetByTestId("wall-form-answered")).ToBeVisibleAsync();
		await form.GetByText("Sí", new() { Exact = true }).ClickAsync();
		await form.GetByTestId("wall-form-submit").ClickAsync();
		await Expect(collaborator.GetByText("Respuestas enviadas")).ToBeVisibleAsync();
		await Expect(form.GetByTestId("wall-form-count")).ToHaveCountAsync(0); // only HR sees how many answered

		// HR exports the Excel with who commented what and the answers.
		await hr.ReloadAsync();
		var hrPost = hr.GetByTestId("wall-pinned").GetByTestId("wall-post").Filter(new() { HasText = marker });
		await Expect(hrPost.GetByTestId("wall-form-count")).ToContainTextAsync("1");
		await hrPost.GetByTestId("wall-post-menu").ClickAsync();
		var download = await hr.RunAndWaitForDownloadAsync(() => hr.GetByTestId("wall-post-export").ClickAsync());
		Assert.EndsWith(".xlsx", download.SuggestedFilename);
		await using var stream = File.OpenRead(await download.PathAsync());
		using (var book = new XLWorkbook(stream))
		{
			var comment = book.Worksheet("Comentarios").RowsUsed().Single(r => r.Cell(5).GetString() == "¿Se puede ir con acompañante?");
			Assert.Equal(collaboratorName, comment.Cell(2).GetString());
			var answers = book.Worksheet("Respuestas");
			Assert.Equal("¿Venís a la fiesta?", answers.Row(3).Cell(6).GetString());
			var answer = answers.RowsUsed().Single(r => r.Cell(2).GetString() == collaboratorName);
			Assert.Equal("Sí", answer.Cell(6).GetString());
			Assert.Equal("Vegetariana", answer.Cell(7).GetString());
		}

		// HR unpins it: it goes back to the feed.
		await hrPost.GetByTestId("wall-post-menu").ClickAsync();
		await hr.GetByTestId("wall-post-pin").ClickAsync();
		await Expect(hr.GetByTestId("wall-pinned").GetByTestId("wall-post").Filter(new() { HasText = marker })).ToHaveCountAsync(0);
		await Expect(hr.GetByTestId("wall-post").Filter(new() { HasText = marker })).ToBeVisibleAsync();

		// Notification preferences.
		await collaborator.GotoAsync("/profile/notifications");
		await Expect(collaborator.GetByTestId("preferences-table")).ToContainTextAsync("Menciones");
		await collaborator.GetByTestId("preferences-save").ClickAsync();
		await Expect(collaborator.GetByText("Guardado")).ToBeVisibleAsync();
	}

	[Fact]
	public async Task The_lead_posts_on_the_team_wall_and_only_the_team_reads_it()
	{
		var leadName = TestData.Unique("lider");
		var memberName = TestData.Unique("miembro");
		var outsiderName = TestData.Unique("ajeno");
		var teamName = await fixture.Api.WithDbAsync(async db =>
		{
			var lead = await PersonAsync(db, leadName, QuorumPermissions.Roles.ProjectManager);
			var member = await PersonAsync(db, memberName, QuorumPermissions.Roles.Collaborator);
			await PersonAsync(db, outsiderName, QuorumPermissions.Roles.Collaborator);
			return (await TestData.TeamAsync(db, lead, member)).Name;
		});

		var lead = await PageAsync(leadName);
		await lead.GotoAsync("/wall");
		await lead.GetByTestId("wall-channel").Filter(new() { HasText = teamName }).ClickAsync();
		await Expect(lead.GetByTestId("wall-channel-title")).ToHaveTextAsync(teamName);
		await Expect(lead.GetByTestId("wall-form-toggle")).ToHaveCountAsync(0);
		var marker = TestData.Unique("retro");
		await lead.Locator("#wall-body").FillAsync($"Retro del sprint: {marker}");
		await lead.GetByTestId("wall-publish").ClickAsync();
		await Expect(lead.GetByTestId("wall-post").Filter(new() { HasText = marker })).ToBeVisibleAsync();

		// A team member reads it (home summary and wall) and can comment, but not post.
		var member = await PageAsync(memberName);
		await Expect(member.GetByTestId("WallHome")).ToBeVisibleAsync();
		await member.GotoAsync("/wall");
		var post = member.GetByTestId("wall-post").Filter(new() { HasText = marker });
		await Expect(post).ToBeVisibleAsync();
		await Expect(post).ToContainTextAsync(teamName);
		await Expect(member.GetByTestId("wall-composer")).ToHaveCountAsync(0);
		await post.GetByTestId("wall-comentar").ClickAsync();
		await post.GetByTestId("wall-comments").Locator("textarea").Last.FillAsync("Llevo los temas");
		await post.GetByTestId("wall-comments").GetByTestId("wall-comment-send").ClickAsync();
		await Expect(post.GetByTestId("wall-comment")).ToContainTextAsync("Llevo los temas");

		// Someone from another team sees neither the channel nor the post.
		var outsider = await PageAsync(outsiderName);
		await outsider.GotoAsync("/wall");
		await Expect(outsider.GetByTestId("wall-channel").Filter(new() { HasText = "Anuncios de RRHH" })).ToBeVisibleAsync();
		await Expect(outsider.GetByTestId("wall-channel").Filter(new() { HasText = teamName })).ToHaveCountAsync(0);
		await Expect(outsider.GetByTestId("wall-post").Filter(new() { HasText = marker })).ToHaveCountAsync(0);
	}
}
