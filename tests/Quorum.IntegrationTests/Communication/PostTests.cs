using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Quorum.Contracts.Communication;
using Quorum.Contracts.Security;
using Quorum.IntegrationTests.Infrastructure;
using Quorum.Model.Communication;
using Quorum.Model.Reports;
using Quorum.Model.Settings;
using Quorum.Services.Common;
using Quorum.Testing;

namespace Quorum.IntegrationTests.Communication;

[Collection(ApiCollection.Name)]
public class PostTests(ApiFixture fixture) : IAsyncLifetime
{
	public Task InitializeAsync() => Task.CompletedTask;

	public Task DisposeAsync() => WallTestKit.RemoveTeamAndProjectChannelsAsync(fixture.Api);

	private readonly QuorumApiFactory _api = fixture.Api;

	[Fact]
	public async Task Collaborator_cannot_announce_but_hr_can_and_people_are_notified()
	{
		var collaborator = await WallTestKit.UserAsync(_api);
		var hr = await WallTestKit.UserAsync(_api, QuorumPermissions.Roles.HumanResources);
		var announcements = await WallTestKit.ChannelIdAsync(_api, ChannelKind.Announcements);
		var general = await WallTestKit.ChannelIdAsync(_api, ChannelKind.General);

		var denied = await collaborator.Client.PostAsJsonAsync("/api/communication/posts", new CreatePostRequest { ChannelId = announcements, Body = "Hola" });
		await Problems.AssertProblemAsync(denied, HttpStatusCode.Forbidden, "wall.announcementNotAllowed");
		var flagged = await collaborator.Client.PostAsJsonAsync("/api/communication/posts", new CreatePostRequest { ChannelId = general, Body = "Hola", IsAnnouncement = true });
		await Problems.AssertProblemAsync(flagged, HttpStatusCode.Forbidden, "wall.announcementNotAllowed");

		var post = await WallTestKit.PostAsync(hr.Client, announcements, "Viernes **no laborable**", title: "Feriado puente");
		Assert.True(post.IsAnnouncement);
		var notified = await WallTestKit.NotificationsAsync(_api, collaborator.User.Id, WallNotificationKinds.Announcement);
		Assert.Contains(notified, n => n.Title.Contains("Feriado puente") && n.Link == WallRoutes.Post(announcements, post.Id));
		Assert.Empty(await WallTestKit.NotificationsAsync(_api, hr.User.Id, WallNotificationKinds.Announcement));
	}

	[Fact]
	public async Task A_user_without_wall_permission_reads_but_cannot_publish()
	{
		var reader = await WallTestKit.UserWithoutPermissionsAsync(_api);
		var general = await WallTestKit.ChannelIdAsync(_api, ChannelKind.General);
		Assert.Equal(HttpStatusCode.OK, (await reader.Client.GetAsync($"/api/communication/feed?channelId={general}")).StatusCode);
		var response = await reader.Client.PostAsJsonAsync("/api/communication/posts", new CreatePostRequest { ChannelId = general, Body = "Hola" });
		Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
	}

	[Fact]
	public async Task Invalid_post_returns_400_with_field_errors()
	{
		var user = await WallTestKit.UserAsync(_api);
		var general = await WallTestKit.ChannelIdAsync(_api, ChannelKind.General);
		var response = await user.Client.PostAsJsonAsync("/api/communication/posts", new CreatePostRequest { ChannelId = general, Body = "" });
		var (status, code, body) = await Problems.ReadAsync(response);
		Assert.Equal(HttpStatusCode.BadRequest, status);
		Assert.Equal("general.validation", code);
		Assert.True(body.GetProperty("errors").TryGetProperty("Body", out _));
	}

	[Fact]
	public async Task Mention_notifies_only_users_that_can_see_the_channel()
	{
		var author = await WallTestKit.UserAsync(_api);
		var teammate = await WallTestKit.UserAsync(_api);
		var outsider = await WallTestKit.UserAsync(_api);
		var team = await _api.WithDbAsync(db => TestData.TeamAsync(db, null, author.Person!.Id, teammate.Person!.Id));
		var channel = (await author.Client.GetFromJsonAsync<ChannelDto>($"/api/communication/channels/team/{team.Id}"))!;

		var post = await WallTestKit.PostAsync(author.Client, channel.Id, $"Hola @{teammate.User.UserName} y @{outsider.User.UserName.ToUpperInvariant()}, miren esto. `@{author.User.UserName}`");

		var mention = Assert.Single(await WallTestKit.NotificationsAsync(_api, teammate.User.Id, WallNotificationKinds.Mention));
		Assert.Equal(WallRoutes.Post(channel.Id, post.Id), mention.Link);
		Assert.Contains(team.Name, mention.Title);
		Assert.Empty(await WallTestKit.NotificationsAsync(_api, outsider.User.Id, WallNotificationKinds.Mention));
		var saved = await _api.WithDbAsync(db => db.Set<Mention>().Where(m => m.TargetId == post.Id).Select(m => m.MentionedUserId).ToListAsync());
		Assert.Equal([teammate.User.Id], saved);

		// Editing keeps the old mention (no second notification).
		var edit = await author.Client.PutAsJsonAsync($"/api/communication/posts/{post.Id}", new UpdatePostRequest { Body = $"Hola @{teammate.User.UserName} (editado)" });
		Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
		Assert.Single(await WallTestKit.NotificationsAsync(_api, teammate.User.Id, WallNotificationKinds.Mention));
	}

	[Fact]
	public async Task Comments_reply_one_level_and_notify_the_authors()
	{
		var author = await WallTestKit.UserAsync(_api);
		var commenter = await WallTestKit.UserAsync(_api);
		var replier = await WallTestKit.UserAsync(_api);
		var general = await WallTestKit.ChannelIdAsync(_api, ChannelKind.General);
		var post = await WallTestKit.PostAsync(author.Client, general, "¿Quién se suma al asado?");

		var root = (await (await commenter.Client.PostAsJsonAsync($"/api/communication/posts/{post.Id}/comments", new CreateCommentRequest { Body = "Yo!" })).Content.ReadFromJsonAsync<CommentDto>())!;
		var reply = (await (await replier.Client.PostAsJsonAsync($"/api/communication/posts/{post.Id}/comments", new CreateCommentRequest { Body = "Yo también", ParentCommentId = root.Id })).Content.ReadFromJsonAsync<CommentDto>())!;
		Assert.Equal(root.Id, reply.ParentCommentId);
		// Answering a reply goes to the same thread.
		var nested = (await (await author.Client.PostAsJsonAsync($"/api/communication/posts/{post.Id}/comments", new CreateCommentRequest { Body = "Genial", ParentCommentId = reply.Id })).Content.ReadFromJsonAsync<CommentDto>())!;
		Assert.Equal(root.Id, nested.ParentCommentId);

		var thread = (await author.Client.GetFromJsonAsync<List<CommentDto>>($"/api/communication/posts/{post.Id}/comments"))!;
		var single = Assert.Single(thread);
		Assert.Equal(2, single.Replies.Count);
		Assert.Equal(3, (await author.Client.GetFromJsonAsync<PostDto>($"/api/communication/posts/{post.Id}"))!.CommentCount);

		Assert.Equal(2, (await WallTestKit.NotificationsAsync(_api, author.User.Id, WallNotificationKinds.Comment)).Count);
		Assert.Equal(2, (await WallTestKit.NotificationsAsync(_api, commenter.User.Id, WallNotificationKinds.Reply)).Count);

		var invalid = await commenter.Client.PostAsJsonAsync($"/api/communication/posts/{post.Id}/comments", new CreateCommentRequest { Body = "x", ParentCommentId = Guid.NewGuid() });
		await Problems.AssertProblemAsync(invalid, HttpStatusCode.BadRequest, "wall.invalidParentComment");

		// Deleting the root keeps the thread (it has replies) as a deleted comment.
		Assert.Equal(HttpStatusCode.NoContent, (await commenter.Client.DeleteAsync($"/api/communication/comments/{root.Id}")).StatusCode);
		var after = Assert.Single((await author.Client.GetFromJsonAsync<List<CommentDto>>($"/api/communication/posts/{post.Id}/comments"))!);
		Assert.True(after.IsDeleted);
		Assert.Equal(string.Empty, after.Body);
		Assert.Equal(HttpStatusCode.Forbidden, (await commenter.Client.DeleteAsync($"/api/communication/comments/{reply.Id}")).StatusCode);
	}

	[Fact]
	public async Task Reactions_toggle_and_show_who_reacted()
	{
		var author = await WallTestKit.UserAsync(_api);
		var fan = await WallTestKit.UserAsync(_api);
		var general = await WallTestKit.ChannelIdAsync(_api, ChannelKind.General);
		var post = await WallTestKit.PostAsync(author.Client, general, "Salió la versión 2");

		var first = (await (await fan.Client.PostAsJsonAsync($"/api/communication/posts/{post.Id}/reactions", new ToggleReactionRequest { Emoji = "🎉" })).Content.ReadFromJsonAsync<List<ReactionSummaryDto>>())!;
		var party = Assert.Single(first);
		Assert.Equal(1, party.Count);
		Assert.True(party.ReactedByMe);
		Assert.Equal([fan.User.DisplayName], party.Users);

		await author.Client.PostAsJsonAsync($"/api/communication/posts/{post.Id}/reactions", new ToggleReactionRequest { Emoji = "🎉" });
		var seen = (await author.Client.GetFromJsonAsync<PostDto>($"/api/communication/posts/{post.Id}"))!;
		Assert.Equal(2, Assert.Single(seen.Reactions).Count);

		var removed = (await (await fan.Client.PostAsJsonAsync($"/api/communication/posts/{post.Id}/reactions", new ToggleReactionRequest { Emoji = "🎉" })).Content.ReadFromJsonAsync<List<ReactionSummaryDto>>())!;
		var left = Assert.Single(removed);
		Assert.False(left.ReactedByMe);
		Assert.Equal(1, left.Count);

		var invalid = await fan.Client.PostAsJsonAsync($"/api/communication/posts/{post.Id}/reactions", new ToggleReactionRequest { Emoji = "<b>" });
		await Problems.AssertProblemAsync(invalid, HttpStatusCode.BadRequest, "wall.invalidEmoji");

		var comment = (await (await author.Client.PostAsJsonAsync($"/api/communication/posts/{post.Id}/comments", new CreateCommentRequest { Body = "Gracias" })).Content.ReadFromJsonAsync<CommentDto>())!;
		var onComment = (await (await fan.Client.PostAsJsonAsync($"/api/communication/comments/{comment.Id}/reactions", new ToggleReactionRequest { Emoji = "👍" })).Content.ReadFromJsonAsync<List<ReactionSummaryDto>>())!;
		Assert.Equal("👍", Assert.Single(onComment).Emoji);
	}

	[Fact]
	public async Task Only_the_author_edits_and_moderators_delete_posts_of_others()
	{
		var author = await WallTestKit.UserAsync(_api);
		var other = await WallTestKit.UserAsync(_api);
		var admin = await WallTestKit.AdminAsync(_api);
		var general = await WallTestKit.ChannelIdAsync(_api, ChannelKind.General);
		var post = await WallTestKit.PostAsync(author.Client, general, "Original");
		Assert.True(post.CanEdit);
		Assert.True(post.CanDelete);
		var seenByOther = (await other.Client.GetFromJsonAsync<PostDto>($"/api/communication/posts/{post.Id}"))!;
		Assert.False(seenByOther.CanEdit);
		Assert.False(seenByOther.CanDelete);

		await Problems.AssertProblemAsync(await other.Client.PutAsJsonAsync($"/api/communication/posts/{post.Id}", new UpdatePostRequest { Body = "Hackeado" }), HttpStatusCode.Forbidden, "wall.notAuthor");
		await Problems.AssertProblemAsync(await other.Client.DeleteAsync($"/api/communication/posts/{post.Id}"), HttpStatusCode.Forbidden, "wall.notAuthor");

		var edited = (await (await author.Client.PutAsJsonAsync($"/api/communication/posts/{post.Id}", new UpdatePostRequest { Body = "Corregido", Title = "Título" })).Content.ReadFromJsonAsync<PostDto>())!;
		Assert.Equal("Corregido", edited.Body);
		Assert.NotNull(edited.EditedAt);

		Assert.Equal(HttpStatusCode.NoContent, (await admin.Client.DeleteAsync($"/api/communication/posts/{post.Id}")).StatusCode);
		Assert.Equal(HttpStatusCode.NotFound, (await author.Client.GetAsync($"/api/communication/posts/{post.Id}")).StatusCode);
		Assert.DoesNotContain((await WallTestKit.FeedAsync(author.Client, general)).Items, p => p.Id == post.Id);
		var audited = await _api.WithDbAsync(db => db.Set<Quorum.Model.Security.AuditLog>().AnyAsync(a => a.EntityId == post.Id.ToString() && a.Action == "wall.postDeletedByModerator"));
		Assert.True(audited);
	}

	[Fact]
	public async Task Feed_of_everything_mixes_visible_channels_only()
	{
		var me = await WallTestKit.UserAsync(_api);
		var other = await WallTestKit.UserAsync(_api);
		var myTeam = await _api.WithDbAsync(db => TestData.TeamAsync(db, null, me.Person!.Id));
		var otherTeam = await _api.WithDbAsync(db => TestData.TeamAsync(db, null, other.Person!.Id));
		var mine = (await me.Client.GetFromJsonAsync<ChannelDto>($"/api/communication/channels/team/{myTeam.Id}"))!;
		var theirs = (await other.Client.GetFromJsonAsync<ChannelDto>($"/api/communication/channels/team/{otherTeam.Id}"))!;
		var general = await WallTestKit.ChannelIdAsync(_api, ChannelKind.General);

		var inMine = await WallTestKit.PostAsync(me.Client, mine.Id, "Equipo propio");
		var inTheirs = await WallTestKit.PostAsync(other.Client, theirs.Id, "Equipo ajeno");
		var inGeneral = await WallTestKit.PostAsync(other.Client, general, "Para todos");

		var feed = await WallTestKit.FeedAsync(me.Client);
		Assert.Contains(feed.Items, p => p.Id == inMine.Id);
		Assert.Contains(feed.Items, p => p.Id == inGeneral.Id);
		Assert.DoesNotContain(feed.Items, p => p.Id == inTheirs.Id);

		var paged = (await me.Client.GetFromJsonAsync<Quorum.Contracts.Common.PagedResult<PostDto>>("/api/communication/feed?pageSize=1&page=2"))!;
		Assert.Single(paged.Items);
		Assert.Equal(2, paged.Page);
	}

	[Fact]
	public async Task Attachments_are_downloaded_only_by_people_that_see_the_post()
	{
		var author = await WallTestKit.UserAsync(_api);
		var outsider = await WallTestKit.UserAsync(_api);
		var team = await _api.WithDbAsync(db => TestData.TeamAsync(db, null, author.Person!.Id));
		var channel = (await author.Client.GetFromJsonAsync<ChannelDto>($"/api/communication/channels/team/{team.Id}"))!;

		using var form = new MultipartFormDataContent();
		var png = new ByteArrayContent([0x89, 0x50, 0x4E, 0x47, 1, 2, 3]);
		png.Headers.ContentType = new MediaTypeHeaderValue("image/png");
		form.Add(png, "file", "../../captura.png");
		var uploaded = (await (await author.Client.PostAsync("/api/communication/attachments", form)).Content.ReadFromJsonAsync<AttachmentDto>())!;
		Assert.Equal("captura.png", uploaded.Name);
		Assert.True(uploaded.IsImage);

		var post = await WallTestKit.PostAsync(author.Client, channel.Id, "Mirá la captura", files: [uploaded.FileId]);
		Assert.Equal(uploaded.FileId, Assert.Single(post.Attachments).FileId);

		var download = await author.Client.GetAsync($"/api/communication/attachments/{uploaded.FileId}");
		Assert.Equal(HttpStatusCode.OK, download.StatusCode);
		Assert.Equal("image/png", download.Content.Headers.ContentType?.MediaType);
		Assert.Equal(7, (await download.Content.ReadAsByteArrayAsync()).Length);
		await Problems.AssertProblemAsync(await outsider.Client.GetAsync($"/api/communication/attachments/{uploaded.FileId}"), HttpStatusCode.NotFound, "wall.attachmentNotFound");

		// An attachment already used cannot be attached again, nor someone else's.
		var reuse = await author.Client.PostAsJsonAsync("/api/communication/posts", new CreatePostRequest { ChannelId = channel.Id, Body = "Otra vez", AttachmentFileIds = [uploaded.FileId] });
		await Problems.AssertProblemAsync(reuse, HttpStatusCode.BadRequest, "wall.attachmentNotFound");

		// Script files are always served as downloads.
		using var html = new MultipartFormDataContent();
		var script = new ByteArrayContent("<script>alert(1)</script>"u8.ToArray());
		script.Headers.ContentType = new MediaTypeHeaderValue("text/html");
		html.Add(script, "file", "pagina.html");
		var page = (await (await author.Client.PostAsync("/api/communication/attachments", html)).Content.ReadFromJsonAsync<AttachmentDto>())!;
		var served = await author.Client.GetAsync($"/api/communication/attachments/{page.FileId}");
		Assert.Equal("application/octet-stream", served.Content.Headers.ContentType?.MediaType);
		Assert.Equal("attachment", served.Content.Headers.ContentDisposition?.DispositionType);
	}

	[Fact]
	public async Task Pinning_requires_permission_and_pinned_posts_are_listed()
	{
		var author = await WallTestKit.UserAsync(_api);
		var hr = await WallTestKit.UserAsync(_api, QuorumPermissions.Roles.HumanResources);
		var general = await WallTestKit.ChannelIdAsync(_api, ChannelKind.General);
		var post = await WallTestKit.PostAsync(author.Client, general, "Reglas del canal");
		Assert.False(post.CanPin);

		Assert.Equal(HttpStatusCode.Forbidden, (await author.Client.PostAsJsonAsync($"/api/communication/posts/{post.Id}/pin", new PinPostRequest { IsPinned = true })).StatusCode);
		var pinned = (await (await hr.Client.PostAsJsonAsync($"/api/communication/posts/{post.Id}/pin", new PinPostRequest { IsPinned = true })).Content.ReadFromJsonAsync<PostDto>())!;
		Assert.True(pinned.IsPinned);
		var list = (await author.Client.GetFromJsonAsync<List<PostDto>>($"/api/communication/pinned?channelId={general}"))!;
		Assert.Contains(list, p => p.Id == post.Id);

		await hr.Client.PostAsJsonAsync($"/api/communication/posts/{post.Id}/pin", new PinPostRequest { IsPinned = false });
		Assert.DoesNotContain((await author.Client.GetFromJsonAsync<List<PostDto>>($"/api/communication/pinned?channelId={general}"))!, p => p.Id == post.Id);
	}

	[Fact]
	public async Task System_publication_creates_the_project_channel_with_a_card_of_the_report()
	{
		var manager = await WallTestKit.UserAsync(_api, QuorumPermissions.Roles.ProjectManager);
		var project = await _api.WithDbAsync(db => TestData.ProjectAsync(db, manager.Person!.Id));
		var report = await _api.WithDbAsync(async db =>
		{
			var r = new RagReport { ProjectId = project.Id, WeekStart = new DateOnly(2026, 12, 14), ComputedStatus = RagStatus.Amber, OverallStatus = RagStatus.Amber, AuthorUserId = manager.User.Id };
			db.Add(r);
			await db.SaveChangesAsync();
			return r;
		});

		Guid postId;
		await using (var scope = _api.Services.CreateAsyncScope())
		{
			var publisher = scope.ServiceProvider.GetServices<IWallPublisher>().First();
			postId = await publisher.PublishAsync(new SystemPost("Project", null, project.Id, manager.User.Id, "Se publicó el RAG semanal.", "RagReport", report.Id));
		}

		var channel = await _api.WithDbAsync(db => db.Set<Channel>().SingleAsync(c => c.ProjectId == project.Id));
		Assert.Equal(ChannelKind.Project, channel.Kind);
		var post = (await manager.Client.GetFromJsonAsync<PostDto>($"/api/communication/posts/{postId}"))!;
		Assert.NotNull(post.Related);
		Assert.Equal("RagReport", post.Related.Type);
		Assert.Equal(project.Name, post.Related.Title);
		Assert.Equal("Amber", post.Related.Status);
		Assert.Equal($"/reports/rag/{report.Id}", post.Related.Link);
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
