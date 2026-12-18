using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Quorum.Contracts.Communication;
using Quorum.Contracts.Security;
using Quorum.IntegrationTests.Infrastructure;
using Quorum.Model.Communication;
using Quorum.Model.Settings;
using Quorum.Testing;

namespace Quorum.IntegrationTests.Communication;

[Collection(ApiCollection.Name)]
public class PostTests(ApiFixture fixture) : IAsyncLifetime
{
	public Task InitializeAsync() => Task.CompletedTask;

	public Task DisposeAsync() => WallTestKit.RemoveTeamChannelsAsync(fixture.Api);

	private readonly QuorumApiFactory _api = fixture.Api;

	private static List<PostQuestionInput> PartyForm() =>
	[
		new() { Text = "¿Venís?", Kind = QuestionKinds.SingleChoice, Options = ["Sí", "No"], IsRequired = true },
		new() { Text = "Comidas", Kind = QuestionKinds.MultipleChoice, Options = ["Vegana", "Sin TACC", "Ninguna"] },
		new() { Text = "¿Desde dónde salís?", Kind = QuestionKinds.Text },
	];

	[Fact]
	public async Task Collaborator_cannot_announce_but_hr_can_and_people_are_notified()
	{
		var collaborator = await WallTestKit.UserAsync(_api);
		var manager = await WallTestKit.UserAsync(_api, QuorumPermissions.Roles.ProjectManager);
		var hr = await WallTestKit.UserAsync(_api, QuorumPermissions.Roles.HumanResources);
		var announcements = await WallTestKit.ChannelIdAsync(_api, ChannelKind.Announcements);

		var denied = await collaborator.Client.PostAsJsonAsync("/api/communication/posts", new CreatePostRequest { ChannelId = announcements, Body = "Hola" });
		await Problems.AssertProblemAsync(denied, HttpStatusCode.Forbidden, "wall.announcementNotAllowed");
		var byManager = await manager.Client.PostAsJsonAsync("/api/communication/posts", new CreatePostRequest { ChannelId = announcements, Body = "Hola" });
		await Problems.AssertProblemAsync(byManager, HttpStatusCode.Forbidden, "wall.announcementNotAllowed");

		var post = await WallTestKit.PostAsync(hr.Client, announcements, "Viernes **no laborable**", title: "Feriado puente");
		Assert.True(post.IsAnnouncement);
		Assert.True(post.CanEdit && post.CanPin && post.CanExport && post.CanDelete);
		var notified = await WallTestKit.NotificationsAsync(_api, collaborator.User.Id, WallNotificationKinds.Announcement);
		Assert.Contains(notified, n => n.Title.Contains("Feriado puente") && n.Link == WallRoutes.Post(announcements, post.Id));
		Assert.Empty(await WallTestKit.NotificationsAsync(_api, hr.User.Id, WallNotificationKinds.Announcement));

		var seen = (await collaborator.Client.GetFromJsonAsync<PostDto>($"/api/communication/posts/{post.Id}"))!;
		Assert.True(seen.CanComment);
		Assert.False(seen.CanEdit || seen.CanPin || seen.CanExport || seen.CanDelete);
	}

	[Fact]
	public async Task Only_the_lead_posts_on_the_team_wall_and_outsiders_cannot_reach_it_through_the_api()
	{
		var (lead, members, channel) = await WallTestKit.TeamAsync(_api, members: 2);
		var member = members[0];
		var outsider = await WallTestKit.UserAsync(_api);
		var otherLead = await WallTestKit.UserAsync(_api, QuorumPermissions.Roles.ProjectManager);
		var hr = await WallTestKit.UserAsync(_api, QuorumPermissions.Roles.HumanResources);

		var byMember = await member.Client.PostAsJsonAsync("/api/communication/posts", new CreatePostRequest { ChannelId = channel.Id, Body = "Hola" });
		await Problems.AssertProblemAsync(byMember, HttpStatusCode.Forbidden, "wall.notTeamLead");
		var byOtherLead = await otherLead.Client.PostAsJsonAsync("/api/communication/posts", new CreatePostRequest { ChannelId = channel.Id, Body = "Hola" });
		await Problems.AssertProblemAsync(byOtherLead, HttpStatusCode.Forbidden, "wall.channelNotVisible");
		var pinned = await lead.Client.PostAsJsonAsync("/api/communication/posts", new CreatePostRequest { ChannelId = channel.Id, Body = "Hola", IsPinned = true });
		await Problems.AssertProblemAsync(pinned, HttpStatusCode.BadRequest, "wall.onlyAnnouncements");
		var withForm = await lead.Client.PostAsJsonAsync("/api/communication/posts", new CreatePostRequest { ChannelId = channel.Id, Body = "Hola", Questions = PartyForm() });
		await Problems.AssertProblemAsync(withForm, HttpStatusCode.BadRequest, "wall.onlyAnnouncements");

		var post = await WallTestKit.PostAsync(lead.Client, channel.Id, "Retro el jueves a las 16 h", title: "Retro");
		Assert.False(post.IsAnnouncement);
		Assert.False(post.CanPin || post.CanExport);
		var notified = await WallTestKit.NotificationsAsync(_api, members[1].User.Id, WallNotificationKinds.TeamPost);
		Assert.Contains(notified, n => n.Link == WallRoutes.Post(channel.Id, post.Id));
		Assert.Empty(await WallTestKit.NotificationsAsync(_api, outsider.User.Id, WallNotificationKinds.TeamPost));

		// Members read and comment.
		Assert.Contains((await WallTestKit.FeedAsync(member.Client)).Items, p => p.Id == post.Id);
		var comment = await member.Client.PostAsJsonAsync($"/api/communication/posts/{post.Id}/comments", new CreateCommentRequest { Body = "Llevo los temas" });
		Assert.Equal(HttpStatusCode.OK, comment.StatusCode);

		// Outsiders (HR included) do not see it anywhere.
		foreach (var stranger in new[] { outsider, hr })
		{
			Assert.DoesNotContain((await WallTestKit.FeedAsync(stranger.Client, history: true)).Items, p => p.Id == post.Id);
			await Problems.AssertProblemAsync(await stranger.Client.GetAsync($"/api/communication/posts/{post.Id}"), HttpStatusCode.Forbidden, "wall.channelNotVisible");
			await Problems.AssertProblemAsync(await stranger.Client.GetAsync($"/api/communication/posts/{post.Id}/comments"), HttpStatusCode.Forbidden, "wall.channelNotVisible");
			await Problems.AssertProblemAsync(await stranger.Client.PostAsJsonAsync($"/api/communication/posts/{post.Id}/comments", new CreateCommentRequest { Body = "Hola" }), HttpStatusCode.Forbidden, "wall.channelNotVisible");
			await Problems.AssertProblemAsync(await stranger.Client.PostAsJsonAsync($"/api/communication/posts/{post.Id}/reactions", new ToggleReactionRequest { Emoji = "👍" }), HttpStatusCode.Forbidden, "wall.channelNotVisible");
			await Problems.AssertProblemAsync(await stranger.Client.GetAsync($"/api/communication/pinned?channelId={channel.Id}"), HttpStatusCode.Forbidden, "wall.channelNotVisible");
		}

		// The administrator sees every team and can post too.
		var admin = await WallTestKit.AdminAsync(_api);
		Assert.Equal(HttpStatusCode.OK, (await admin.Client.GetAsync($"/api/communication/posts/{post.Id}")).StatusCode);
		await WallTestKit.PostAsync(admin.Client, channel.Id, "Saludos de la dirección");
	}

	[Fact]
	public async Task Invalid_post_returns_400_with_field_errors()
	{
		var hr = await WallTestKit.UserAsync(_api, QuorumPermissions.Roles.HumanResources);
		var announcements = await WallTestKit.ChannelIdAsync(_api, ChannelKind.Announcements);
		var response = await hr.Client.PostAsJsonAsync("/api/communication/posts", new CreatePostRequest { ChannelId = announcements, Body = "" });
		var (status, code, body) = await Problems.ReadAsync(response);
		Assert.Equal(HttpStatusCode.BadRequest, status);
		Assert.Equal("general.validation", code);
		Assert.True(body.GetProperty("errors").TryGetProperty("Body", out _));

		var badForm = await hr.Client.PostAsJsonAsync("/api/communication/posts", new CreatePostRequest
		{
			ChannelId = announcements, Body = "Encuesta", Questions = [new() { Text = "¿Cuál?", Kind = QuestionKinds.SingleChoice, Options = ["Única"] }],
		});
		var (formStatus, _, formBody) = await Problems.ReadAsync(badForm);
		Assert.Equal(HttpStatusCode.BadRequest, formStatus);
		Assert.True(formBody.GetProperty("errors").TryGetProperty("Questions[0].Options", out _), formBody.ToString());
	}

	[Fact]
	public async Task Mention_notifies_only_users_that_can_see_the_channel()
	{
		var (lead, members, channel) = await WallTestKit.TeamAsync(_api);
		var teammate = members[0];
		var outsider = await WallTestKit.UserAsync(_api);

		var post = await WallTestKit.PostAsync(lead.Client, channel.Id, $"Hola @{teammate.User.UserName} y @{outsider.User.UserName.ToUpperInvariant()}, miren esto. `@{lead.User.UserName}`");

		var mention = Assert.Single(await WallTestKit.NotificationsAsync(_api, teammate.User.Id, WallNotificationKinds.Mention));
		Assert.Equal(WallRoutes.Post(channel.Id, post.Id), mention.Link);
		Assert.Contains(channel.Name, mention.Title);
		Assert.Empty(await WallTestKit.NotificationsAsync(_api, outsider.User.Id, WallNotificationKinds.Mention));
		var saved = await _api.WithDbAsync(db => db.Set<Mention>().Where(m => m.TargetId == post.Id).Select(m => m.MentionedUserId).ToListAsync());
		Assert.Equal([teammate.User.Id], saved);
		// Mentioned people get the mention, not also the team post notification.
		Assert.Empty(await WallTestKit.NotificationsAsync(_api, teammate.User.Id, WallNotificationKinds.TeamPost));

		// Editing keeps the old mention (no second notification).
		var edit = await lead.Client.PutAsJsonAsync($"/api/communication/posts/{post.Id}", new UpdatePostRequest { Body = $"Hola @{teammate.User.UserName} (editado)" });
		Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
		Assert.Single(await WallTestKit.NotificationsAsync(_api, teammate.User.Id, WallNotificationKinds.Mention));
	}

	[Fact]
	public async Task Comments_reply_one_level_and_notify_the_authors()
	{
		var hr = await WallTestKit.UserAsync(_api, QuorumPermissions.Roles.HumanResources);
		var commenter = await WallTestKit.UserAsync(_api);
		var replier = await WallTestKit.UserAsync(_api);
		var announcements = await WallTestKit.ChannelIdAsync(_api, ChannelKind.Announcements);
		var post = await WallTestKit.PostAsync(hr.Client, announcements, "¿Quién se suma al asado de fin de año?");

		var root = (await (await commenter.Client.PostAsJsonAsync($"/api/communication/posts/{post.Id}/comments", new CreateCommentRequest { Body = "Yo!" })).Content.ReadFromJsonAsync<CommentDto>())!;
		var reply = (await (await replier.Client.PostAsJsonAsync($"/api/communication/posts/{post.Id}/comments", new CreateCommentRequest { Body = "Yo también", ParentCommentId = root.Id })).Content.ReadFromJsonAsync<CommentDto>())!;
		Assert.Equal(root.Id, reply.ParentCommentId);
		// Answering a reply goes to the same thread.
		var nested = (await (await hr.Client.PostAsJsonAsync($"/api/communication/posts/{post.Id}/comments", new CreateCommentRequest { Body = "Genial", ParentCommentId = reply.Id })).Content.ReadFromJsonAsync<CommentDto>())!;
		Assert.Equal(root.Id, nested.ParentCommentId);

		var thread = (await hr.Client.GetFromJsonAsync<List<CommentDto>>($"/api/communication/posts/{post.Id}/comments"))!;
		var single = Assert.Single(thread);
		Assert.Equal(2, single.Replies.Count);
		Assert.True(single.CanDelete); // HR moderates the comments of the announcements
		Assert.Equal(3, (await hr.Client.GetFromJsonAsync<PostDto>($"/api/communication/posts/{post.Id}"))!.CommentCount);

		Assert.Equal(2, (await WallTestKit.NotificationsAsync(_api, hr.User.Id, WallNotificationKinds.Comment)).Count);
		Assert.Equal(2, (await WallTestKit.NotificationsAsync(_api, commenter.User.Id, WallNotificationKinds.Reply)).Count);

		var invalid = await commenter.Client.PostAsJsonAsync($"/api/communication/posts/{post.Id}/comments", new CreateCommentRequest { Body = "x", ParentCommentId = Guid.NewGuid() });
		await Problems.AssertProblemAsync(invalid, HttpStatusCode.BadRequest, "wall.invalidParentComment");

		// Deleting the root keeps the thread (it has replies) as a deleted comment.
		Assert.Equal(HttpStatusCode.NoContent, (await commenter.Client.DeleteAsync($"/api/communication/comments/{root.Id}")).StatusCode);
		var after = Assert.Single((await hr.Client.GetFromJsonAsync<List<CommentDto>>($"/api/communication/posts/{post.Id}/comments"))!);
		Assert.True(after.IsDeleted);
		Assert.Equal(string.Empty, after.Body);
		Assert.Equal(HttpStatusCode.Forbidden, (await commenter.Client.DeleteAsync($"/api/communication/comments/{reply.Id}")).StatusCode);
		Assert.Equal(HttpStatusCode.NoContent, (await hr.Client.DeleteAsync($"/api/communication/comments/{reply.Id}")).StatusCode);
	}

	[Fact]
	public async Task Reactions_toggle_and_show_who_reacted()
	{
		var hr = await WallTestKit.UserAsync(_api, QuorumPermissions.Roles.HumanResources);
		var fan = await WallTestKit.UserAsync(_api);
		var announcements = await WallTestKit.ChannelIdAsync(_api, ChannelKind.Announcements);
		var post = await WallTestKit.PostAsync(hr.Client, announcements, "Salió la versión 2 del convenio");

		var first = (await (await fan.Client.PostAsJsonAsync($"/api/communication/posts/{post.Id}/reactions", new ToggleReactionRequest { Emoji = "🎉" })).Content.ReadFromJsonAsync<List<ReactionSummaryDto>>())!;
		var party = Assert.Single(first);
		Assert.Equal(1, party.Count);
		Assert.True(party.ReactedByMe);
		Assert.Equal([fan.User.DisplayName], party.Users);

		await hr.Client.PostAsJsonAsync($"/api/communication/posts/{post.Id}/reactions", new ToggleReactionRequest { Emoji = "🎉" });
		var seen = (await hr.Client.GetFromJsonAsync<PostDto>($"/api/communication/posts/{post.Id}"))!;
		Assert.Equal(2, Assert.Single(seen.Reactions).Count);

		var removed = (await (await fan.Client.PostAsJsonAsync($"/api/communication/posts/{post.Id}/reactions", new ToggleReactionRequest { Emoji = "🎉" })).Content.ReadFromJsonAsync<List<ReactionSummaryDto>>())!;
		var left = Assert.Single(removed);
		Assert.False(left.ReactedByMe);
		Assert.Equal(1, left.Count);

		var invalid = await fan.Client.PostAsJsonAsync($"/api/communication/posts/{post.Id}/reactions", new ToggleReactionRequest { Emoji = "<b>" });
		await Problems.AssertProblemAsync(invalid, HttpStatusCode.BadRequest, "wall.invalidEmoji");

		var comment = (await (await hr.Client.PostAsJsonAsync($"/api/communication/posts/{post.Id}/comments", new CreateCommentRequest { Body = "Gracias" })).Content.ReadFromJsonAsync<CommentDto>())!;
		var onComment = (await (await fan.Client.PostAsJsonAsync($"/api/communication/comments/{comment.Id}/reactions", new ToggleReactionRequest { Emoji = "👍" })).Content.ReadFromJsonAsync<List<ReactionSummaryDto>>())!;
		Assert.Equal("👍", Assert.Single(onComment).Emoji);
	}

	[Fact]
	public async Task Any_hr_person_edits_pins_and_removes_announcements_and_the_record_stays()
	{
		var author = await WallTestKit.UserAsync(_api, QuorumPermissions.Roles.HumanResources);
		var otherHr = await WallTestKit.UserAsync(_api, QuorumPermissions.Roles.HumanResources);
		var collaborator = await WallTestKit.UserAsync(_api);
		var announcements = await WallTestKit.ChannelIdAsync(_api, ChannelKind.Announcements);
		var post = await WallTestKit.PostAsync(author.Client, announcements, "Original");
		await collaborator.Client.PostAsJsonAsync($"/api/communication/posts/{post.Id}/comments", new CreateCommentRequest { Body = "Leído" });

		await Problems.AssertProblemAsync(await collaborator.Client.PutAsJsonAsync($"/api/communication/posts/{post.Id}", new UpdatePostRequest { Body = "Hackeado" }), HttpStatusCode.Forbidden, "wall.notAuthor");
		await Problems.AssertProblemAsync(await collaborator.Client.DeleteAsync($"/api/communication/posts/{post.Id}"), HttpStatusCode.Forbidden, "wall.notAuthor");
		Assert.Equal(HttpStatusCode.Forbidden, (await collaborator.Client.PostAsJsonAsync($"/api/communication/posts/{post.Id}/pin", new PinPostRequest { IsPinned = true })).StatusCode);

		var edited = (await (await otherHr.Client.PutAsJsonAsync($"/api/communication/posts/{post.Id}", new UpdatePostRequest { Body = "Corregido", Title = "Título" })).Content.ReadFromJsonAsync<PostDto>())!;
		Assert.Equal("Corregido", edited.Body);
		Assert.NotNull(edited.EditedAt);
		var pinned = (await (await otherHr.Client.PostAsJsonAsync($"/api/communication/posts/{post.Id}/pin", new PinPostRequest { IsPinned = true })).Content.ReadFromJsonAsync<PostDto>())!;
		Assert.True(pinned.IsPinned);

		Assert.Equal(HttpStatusCode.NoContent, (await otherHr.Client.DeleteAsync($"/api/communication/posts/{post.Id}")).StatusCode);
		Assert.Equal(HttpStatusCode.NotFound, (await collaborator.Client.GetAsync($"/api/communication/posts/{post.Id}")).StatusCode);
		Assert.DoesNotContain((await collaborator.Client.GetFromJsonAsync<List<PostDto>>("/api/communication/pinned"))!, p => p.Id == post.Id);
		// Logical delete: the post and its comments stay in the database for the record.
		var stored = await _api.WithDbAsync(db => db.Set<Post>().Include(p => p.Comments).SingleAsync(p => p.Id == post.Id));
		Assert.NotNull(stored.DeletedAt);
		Assert.False(stored.IsPinned);
		Assert.Single(stored.Comments);
		var audited = await _api.WithDbAsync(db => db.Set<Quorum.Model.Security.AuditLog>().AnyAsync(a => a.EntityId == post.Id.ToString() && a.Action == "wall.announcementRemoved"));
		Assert.True(audited);
	}

	[Fact]
	public async Task Pinned_announcements_come_first_and_the_feed_is_newest_first_paged_and_limited_to_the_recent_window()
	{
		var hr = await WallTestKit.UserAsync(_api, QuorumPermissions.Roles.HumanResources);
		var (lead, members, channel) = await WallTestKit.TeamAsync(_api);
		var member = members[0];
		var announcements = await WallTestKit.ChannelIdAsync(_api, ChannelKind.Announcements);

		var oldPinned = await WallTestKit.PostAsync(hr.Client, announcements, "Fijado viejo", pinned: true);
		var newPinned = await WallTestKit.PostAsync(hr.Client, announcements, "Fijado nuevo", pinned: true);
		var first = await WallTestKit.PostAsync(lead.Client, channel.Id, "Primera");
		var second = await WallTestKit.PostAsync(lead.Client, channel.Id, "Segunda");
		var third = await WallTestKit.PostAsync(lead.Client, channel.Id, "Tercera");
		var ancient = await WallTestKit.PostAsync(lead.Client, channel.Id, "Del año pasado");
		var now = _api.Clock.GetUtcNow();
		await _api.WithDbAsync(async db =>
		{
			await db.Set<Post>().Where(p => p.Id == oldPinned.Id).ExecuteUpdateAsync(u => u.SetProperty(p => p.CreatedAt, now.AddDays(-200)));
			await db.Set<Post>().Where(p => p.Id == newPinned.Id).ExecuteUpdateAsync(u => u.SetProperty(p => p.CreatedAt, now.AddMinutes(1)));
			await db.Set<Post>().Where(p => p.Id == first.Id).ExecuteUpdateAsync(u => u.SetProperty(p => p.CreatedAt, now.AddDays(-30)));
			await db.Set<Post>().Where(p => p.Id == second.Id).ExecuteUpdateAsync(u => u.SetProperty(p => p.CreatedAt, now.AddDays(-2)));
			await db.Set<Post>().Where(p => p.Id == ancient.Id).ExecuteUpdateAsync(u => u.SetProperty(p => p.CreatedAt, now.AddDays(-(WallLimits.RecentDays + 30))));
		});

		// Pinned: every pinned announcement (old ones too), newest first; never in the feed.
		var pinned = (await member.Client.GetFromJsonAsync<List<PostDto>>("/api/communication/pinned"))!;
		Assert.True(pinned.FindIndex(p => p.Id == newPinned.Id) < pinned.FindIndex(p => p.Id == oldPinned.Id));
		Assert.Empty((await member.Client.GetFromJsonAsync<List<PostDto>>($"/api/communication/pinned?channelId={channel.Id}"))!);
		var all = await WallTestKit.FeedAsync(member.Client, history: true);
		Assert.DoesNotContain(all.Items, p => p.IsPinned);

		// Team feed: newest first, the old post only with the history.
		var recent = await WallTestKit.FeedAsync(member.Client, channel.Id);
		Assert.Equal([third.Id, second.Id, first.Id], recent.Items.Select(p => p.Id));
		Assert.Equal(3, recent.Total);
		Assert.True(recent.HasOlder);
		var page = await WallTestKit.FeedAsync(member.Client, channel.Id, pageSize: 1, skip: 1);
		Assert.Equal(second.Id, Assert.Single(page.Items).Id);
		var history = await WallTestKit.FeedAsync(member.Client, channel.Id, skip: 3, history: true);
		Assert.Equal(ancient.Id, Assert.Single(history.Items).Id);
		Assert.Equal(4, history.Total);
		Assert.False(history.HasOlder);

		// Unpinned, an old announcement falls into the history.
		await hr.Client.PostAsJsonAsync($"/api/communication/posts/{oldPinned.Id}/pin", new PinPostRequest { IsPinned = false });
		Assert.DoesNotContain((await WallTestKit.FeedAsync(member.Client, announcements)).Items, p => p.Id == oldPinned.Id);
		Assert.Contains((await WallTestKit.FeedAsync(member.Client, announcements, history: true)).Items, p => p.Id == oldPinned.Id);
		await hr.Client.PostAsJsonAsync($"/api/communication/posts/{newPinned.Id}/pin", new PinPostRequest { IsPinned = false });
	}

	[Fact]
	public async Task People_answer_the_form_once_and_can_change_it_and_questions_lock_after_the_first_answer()
	{
		var hr = await WallTestKit.UserAsync(_api, QuorumPermissions.Roles.HumanResources);
		var collaborator = await WallTestKit.UserAsync(_api);
		var announcements = await WallTestKit.ChannelIdAsync(_api, ChannelKind.Announcements);
		var post = await WallTestKit.PostAsync(hr.Client, announcements, "Fiesta de fin de año", title: "Fiesta", questions: PartyForm());
		Assert.Equal(3, post.Questions.Count);
		var (attend, food, from) = (post.Questions[0], post.Questions[1], post.Questions[2]);

		// Before answers HR can still change the questions.
		var reworded = PartyForm();
		reworded[2].Text = "¿Usás el transporte?";
		var changed = (await (await hr.Client.PutAsJsonAsync($"/api/communication/posts/{post.Id}", new UpdatePostRequest { Body = post.Body, Questions = reworded })).Content.ReadFromJsonAsync<PostDto>())!;
		Assert.Equal("¿Usás el transporte?", changed.Questions[2].Text);
		(attend, food, from) = (changed.Questions[0], changed.Questions[1], changed.Questions[2]);

		var missing = await collaborator.Client.PutAsJsonAsync($"/api/communication/posts/{post.Id}/form-response", new SubmitFormResponseRequest
		{
			Answers = [new FormAnswerInput { QuestionId = food.Id, Options = ["Vegana"] }],
		});
		await Problems.AssertProblemAsync(missing, HttpStatusCode.BadRequest, "wall.answerRequired");
		var wrong = await collaborator.Client.PutAsJsonAsync($"/api/communication/posts/{post.Id}/form-response", new SubmitFormResponseRequest
		{
			Answers = [new FormAnswerInput { QuestionId = attend.Id, Options = ["Quizás"] }],
		});
		await Problems.AssertProblemAsync(wrong, HttpStatusCode.BadRequest, "wall.invalidAnswer");

		var answered = (await (await collaborator.Client.PutAsJsonAsync($"/api/communication/posts/{post.Id}/form-response", new SubmitFormResponseRequest
		{
			Answers =
			[
				new FormAnswerInput { QuestionId = attend.Id, Options = ["Sí"] },
				new FormAnswerInput { QuestionId = food.Id, Options = ["Sin TACC", "Vegana"] },
				new FormAnswerInput { QuestionId = from.Id, Text = "Desde la oficina" },
			],
		})).Content.ReadFromJsonAsync<PostDto>())!;
		Assert.NotNull(answered.MyResponse);
		Assert.Equal(["Vegana", "Sin TACC"], answered.MyResponse.Answers.Single(a => a.QuestionId == food.Id).Options);
		Assert.Equal(1, answered.ResponseCount);

		// Answering again replaces the previous answers (one response per person).
		var again = (await (await collaborator.Client.PutAsJsonAsync($"/api/communication/posts/{post.Id}/form-response", new SubmitFormResponseRequest
		{
			Answers = [new FormAnswerInput { QuestionId = attend.Id, Options = ["No"] }],
		})).Content.ReadFromJsonAsync<PostDto>())!;
		Assert.Equal(1, again.ResponseCount);
		Assert.NotNull(again.MyResponse!.EditedAt);
		Assert.Equal(["No"], Assert.Single(again.MyResponse.Answers).Options);
		Assert.Null((await hr.Client.GetFromJsonAsync<PostDto>($"/api/communication/posts/{post.Id}"))!.MyResponse);

		// With answers the questions cannot change, the text can.
		var locked = await hr.Client.PutAsJsonAsync($"/api/communication/posts/{post.Id}", new UpdatePostRequest { Body = "Cambia", Questions = PartyForm() });
		await Problems.AssertProblemAsync(locked, HttpStatusCode.Conflict, "wall.formHasResponses");
		var same = changed.Questions.Select(q => new PostQuestionInput { Text = q.Text, Kind = q.Kind, Options = q.Options.ToList(), IsRequired = q.IsRequired }).ToList();
		Assert.Equal(HttpStatusCode.OK, (await hr.Client.PutAsJsonAsync($"/api/communication/posts/{post.Id}", new UpdatePostRequest { Body = "Cambia el texto", Questions = same })).StatusCode);
		Assert.Equal(HttpStatusCode.OK, (await hr.Client.PutAsJsonAsync($"/api/communication/posts/{post.Id}", new UpdatePostRequest { Body = "Sin tocar el formulario" })).StatusCode);

		var noForm = await WallTestKit.PostAsync(hr.Client, announcements, "Sin formulario");
		var none = await collaborator.Client.PutAsJsonAsync($"/api/communication/posts/{noForm.Id}/form-response", new SubmitFormResponseRequest());
		await Problems.AssertProblemAsync(none, HttpStatusCode.BadRequest, "wall.noForm");
	}

	[Fact]
	public async Task Hr_exports_to_excel_who_commented_what_and_the_answers_and_nobody_else_can()
	{
		var hr = await WallTestKit.UserAsync(_api, QuorumPermissions.Roles.HumanResources);
		var admin = await WallTestKit.AdminAsync(_api);
		var collaborator = await WallTestKit.UserAsync(_api);
		var manager = await WallTestKit.UserAsync(_api, QuorumPermissions.Roles.ProjectManager);
		var announcements = await WallTestKit.ChannelIdAsync(_api, ChannelKind.Announcements);
		var post = await WallTestKit.PostAsync(hr.Client, announcements, "Fiesta", title: "Fiesta de fin de año", questions: PartyForm());
		await collaborator.Client.PostAsJsonAsync($"/api/communication/posts/{post.Id}/comments", new CreateCommentRequest { Body = "¿Se puede ir con acompañante?" });
		await collaborator.Client.PutAsJsonAsync($"/api/communication/posts/{post.Id}/form-response", new SubmitFormResponseRequest
		{
			Answers =
			[
				new FormAnswerInput { QuestionId = post.Questions[0].Id, Options = ["Sí"] },
				new FormAnswerInput { QuestionId = post.Questions[1].Id, Options = ["Vegana", "Sin TACC"] },
			],
		});

		var response = await hr.Client.GetAsync($"/api/communication/posts/{post.Id}/export");
		Assert.Equal(HttpStatusCode.OK, response.StatusCode);
		Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", response.Content.Headers.ContentType?.MediaType);
		Assert.StartsWith("anuncio-fiesta-de-fin-de-ano-", response.Content.Headers.ContentDisposition?.FileNameStar ?? response.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
		using (var book = new XLWorkbook(await response.Content.ReadAsStreamAsync()))
		{
			var comments = book.Worksheet("Comentarios");
			var commentRow = comments.RowsUsed().Single(r => r.Cell(5).GetString() == "¿Se puede ir con acompañante?");
			Assert.Equal(collaborator.Person!.FullName, commentRow.Cell(1).GetString());
			Assert.Equal(collaborator.User.UserName, commentRow.Cell(2).GetString());
			var answers = book.Worksheet("Respuestas");
			var header = answers.Row(3);
			Assert.Equal("¿Venís?", header.Cell(6).GetString());
			var answerRow = answers.RowsUsed().Single(r => r.Cell(2).GetString() == collaborator.User.UserName);
			Assert.Equal("Sí", answerRow.Cell(6).GetString());
			Assert.Equal("Vegana, Sin TACC", answerRow.Cell(7).GetString());
		}
		Assert.Equal(HttpStatusCode.OK, (await admin.Client.GetAsync($"/api/communication/posts/{post.Id}/export")).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await collaborator.Client.GetAsync($"/api/communication/posts/{post.Id}/export")).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await manager.Client.GetAsync($"/api/communication/posts/{post.Id}/export")).StatusCode);

		// Team posts are not exported (only announcements).
		var (lead, _, channel) = await WallTestKit.TeamAsync(_api);
		var teamPost = await WallTestKit.PostAsync(lead.Client, channel.Id, "Del equipo");
		Assert.Equal(HttpStatusCode.Forbidden, (await admin.Client.GetAsync($"/api/communication/posts/{teamPost.Id}/export")).StatusCode);
	}

	[Fact]
	public async Task Attachments_are_downloaded_only_by_people_that_see_the_post()
	{
		var (lead, _, channel) = await WallTestKit.TeamAsync(_api);
		var outsider = await WallTestKit.UserAsync(_api);

		using var form = new MultipartFormDataContent();
		var png = new ByteArrayContent([0x89, 0x50, 0x4E, 0x47, 1, 2, 3]);
		png.Headers.ContentType = new MediaTypeHeaderValue("image/png");
		form.Add(png, "file", "../../captura.png");
		var uploaded = (await (await lead.Client.PostAsync("/api/communication/attachments", form)).Content.ReadFromJsonAsync<AttachmentDto>())!;
		Assert.Equal("captura.png", uploaded.Name);
		Assert.True(uploaded.IsImage);

		var post = await WallTestKit.PostAsync(lead.Client, channel.Id, "Mirá la captura", files: [uploaded.FileId]);
		Assert.Equal(uploaded.FileId, Assert.Single(post.Attachments).FileId);

		var download = await lead.Client.GetAsync($"/api/communication/attachments/{uploaded.FileId}");
		Assert.Equal(HttpStatusCode.OK, download.StatusCode);
		Assert.Equal("image/png", download.Content.Headers.ContentType?.MediaType);
		Assert.Equal(7, (await download.Content.ReadAsByteArrayAsync()).Length);
		await Problems.AssertProblemAsync(await outsider.Client.GetAsync($"/api/communication/attachments/{uploaded.FileId}"), HttpStatusCode.NotFound, "wall.attachmentNotFound");

		// An attachment already used cannot be attached again, nor someone else's.
		var reuse = await lead.Client.PostAsJsonAsync("/api/communication/posts", new CreatePostRequest { ChannelId = channel.Id, Body = "Otra vez", AttachmentFileIds = [uploaded.FileId] });
		await Problems.AssertProblemAsync(reuse, HttpStatusCode.BadRequest, "wall.attachmentNotFound");

		// Script files are always served as downloads.
		using var html = new MultipartFormDataContent();
		var script = new ByteArrayContent("<script>alert(1)</script>"u8.ToArray());
		script.Headers.ContentType = new MediaTypeHeaderValue("text/html");
		html.Add(script, "file", "pagina.html");
		var page = (await (await lead.Client.PostAsync("/api/communication/attachments", html)).Content.ReadFromJsonAsync<AttachmentDto>())!;
		var served = await lead.Client.GetAsync($"/api/communication/attachments/{page.FileId}");
		Assert.Equal("application/octet-stream", served.Content.Headers.ContentType?.MediaType);
		Assert.Equal("attachment", served.Content.Headers.ContentDisposition?.DispositionType);
	}

	[Fact]
	public async Task Uploaded_file_records_the_hash()
	{
		var author = await WallTestKit.UserAsync(_api);
		using var form = new MultipartFormDataContent();
		form.Add(new ByteArrayContent("hola"u8.ToArray()), "file", "nota.txt");
		var uploaded = (await (await author.Client.PostAsync("/api/communication/attachments", form)).Content.ReadFromJsonAsync<AttachmentDto>())!;
		var stored = await _api.WithDbAsync(db => db.Set<StoredFile>().SingleAsync(f => f.Id == uploaded.FileId));
		Assert.Equal("b221d9dbb083a7f33428d7c2a3c3198ae925614d70210e28716ccaa7cd4ddb79", stored.Sha256);
		Assert.Equal(author.User.Id, stored.CreatedBy);
	}
}
