using Quorum.Contracts.Communication;
using Quorum.Contracts.Errors;
using Quorum.Contracts.Security;
using Quorum.Model.Communication;
using Quorum.Model.Security;
using Quorum.Services.Common;
using Quorum.Services.Communication;
using Quorum.Services.Settings;

namespace Quorum.UnitTests.Communication;

public class WallRulesTests
{
	private static readonly Guid Team = Guid.NewGuid();
	private static readonly string[] Hr = [QuorumPermissions.Wall.Post, QuorumPermissions.Wall.Announce];

	private static WallViewer Viewer(bool admin = false, string[]? permissions = null, Guid[]? teams = null, Guid[]? led = null) =>
		new(Guid.NewGuid(), Guid.NewGuid(), admin, (permissions ?? [QuorumPermissions.Wall.Post]).ToHashSet(), (teams ?? []).Concat(led ?? []).ToHashSet(), (led ?? []).ToHashSet());

	[Fact]
	public void Everybody_sees_the_announcements_and_only_members_or_the_administrator_a_team()
	{
		var member = Viewer(teams: [Team]);
		var outsider = Viewer(permissions: []);
		var admin = Viewer(admin: true);
		Assert.True(ChannelRules.CanSee(outsider, ChannelKind.Announcements, null));
		Assert.True(ChannelRules.CanSee(member, ChannelKind.Team, Team));
		Assert.False(ChannelRules.CanSee(outsider, ChannelKind.Team, Team));
		Assert.False(ChannelRules.CanSee(member, ChannelKind.Team, null));
		Assert.True(ChannelRules.CanSee(admin, ChannelKind.Team, Team));
	}

	[Fact]
	public void Hr_publishes_announcements_and_the_lead_publishes_on_the_team_wall()
	{
		var collaborator = Viewer(teams: [Team]);
		var hr = Viewer(permissions: Hr);
		var lead = Viewer(led: [Team]);
		var admin = Viewer(admin: true);
		Assert.False(ChannelRules.CanPost(collaborator, ChannelKind.Announcements, null, false));
		Assert.True(ChannelRules.CanPost(hr, ChannelKind.Announcements, null, false));
		Assert.False(ChannelRules.CanPost(collaborator, ChannelKind.Team, Team, false));
		Assert.False(ChannelRules.CanPost(hr, ChannelKind.Team, Team, false));
		Assert.True(ChannelRules.CanPost(lead, ChannelKind.Team, Team, false));
		Assert.False(ChannelRules.CanPost(lead, ChannelKind.Team, Team, true));
		Assert.True(ChannelRules.CanPost(admin, ChannelKind.Team, Team, false));
	}

	[Fact]
	public void Everybody_that_sees_comments_and_hr_manages_the_announcements()
	{
		var collaborator = Viewer(teams: [Team]);
		var hr = Viewer(permissions: Hr);
		var reader = Viewer(permissions: [], teams: [Team]);
		Assert.True(ChannelRules.CanComment(collaborator, ChannelKind.Announcements, null, false));
		Assert.True(ChannelRules.CanComment(collaborator, ChannelKind.Team, Team, false));
		Assert.False(ChannelRules.CanComment(hr, ChannelKind.Team, Team, false));
		Assert.False(ChannelRules.CanComment(reader, ChannelKind.Team, Team, false));

		var author = Guid.NewGuid();
		Assert.True(ChannelRules.CanEdit(hr, ChannelKind.Announcements, author, false));
		Assert.True(ChannelRules.CanDelete(hr, ChannelKind.Announcements, null, author));
		Assert.True(ChannelRules.CanPin(hr, ChannelKind.Announcements));
		Assert.True(ChannelRules.CanExport(hr, ChannelKind.Announcements));
		Assert.False(ChannelRules.CanEdit(collaborator, ChannelKind.Announcements, author, false));
		Assert.False(ChannelRules.CanPin(collaborator, ChannelKind.Announcements));
		Assert.False(ChannelRules.CanExport(collaborator, ChannelKind.Announcements));
		Assert.False(ChannelRules.CanPin(hr, ChannelKind.Team));
		Assert.False(ChannelRules.CanExport(hr, ChannelKind.Team));
	}

	[Fact]
	public void On_a_team_wall_the_author_edits_and_the_lead_removes()
	{
		var lead = Viewer(led: [Team]);
		var otherLead = Viewer(led: [Guid.NewGuid()]);
		var member = Viewer(teams: [Team]);
		Assert.True(ChannelRules.CanEdit(lead, ChannelKind.Team, lead.UserId, false));
		Assert.False(ChannelRules.CanEdit(member, ChannelKind.Team, lead.UserId, false));
		Assert.True(ChannelRules.CanDelete(lead, ChannelKind.Team, Team, Guid.NewGuid()));
		Assert.False(ChannelRules.CanDelete(otherLead, ChannelKind.Team, Team, Guid.NewGuid()));
		Assert.True(ChannelRules.CanDeleteComment(lead, ChannelKind.Team, Team, member.UserId));
		Assert.True(ChannelRules.CanDeleteComment(member, ChannelKind.Team, Team, member.UserId));
		Assert.False(ChannelRules.CanDeleteComment(member, ChannelKind.Team, Team, lead.UserId));
	}

	[Fact]
	public void Only_moderators_archive_and_only_team_channels()
	{
		var moderator = Viewer(permissions: [QuorumPermissions.Wall.Moderate]);
		Assert.True(ChannelRules.CanArchive(moderator, ChannelKind.Team));
		Assert.False(ChannelRules.CanArchive(moderator, ChannelKind.Announcements));
		Assert.False(ChannelRules.CanArchive(Viewer(), ChannelKind.Team));
	}

	[Fact]
	public void Teams_of_a_person_are_current_memberships_and_led_teams()
	{
		var me = Guid.NewGuid();
		var current = Guid.NewGuid();
		var past = Guid.NewGuid();
		var future = Guid.NewGuid();
		var led = Guid.NewGuid();
		var today = new DateOnly(2026, 12, 15);
		var teams = ChannelRules.TeamsOf(me, today,
			[(current, me, new DateOnly(2026, 1, 1), null), (past, me, new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31)), (future, me, new DateOnly(2027, 1, 1), null), (Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 1, 1), null)],
			[(led, me), (Guid.NewGuid(), null)]);
		Assert.Equal(new HashSet<Guid> { current, led }, teams);
	}

	[Fact]
	public void The_recent_window_is_the_last_sixty_days()
	{
		var now = new DateTimeOffset(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);
		Assert.Equal(60, WallLimits.RecentDays);
		Assert.Equal(new DateTimeOffset(2026, 10, 18, 12, 0, 0, TimeSpan.Zero), WallFeedRules.RecentSince(now));
	}

	private static List<PostQuestion> Form() =>
	[
		new() { Position = 0, Text = "¿Venís?", Kind = QuestionKind.SingleChoice, Options = ["Sí", "No"], IsRequired = true },
		new() { Position = 1, Text = "Comidas", Kind = QuestionKind.MultipleChoice, Options = ["Vegana", "Sin TACC", "Ninguna"] },
		new() { Position = 2, Text = "Comentarios", Kind = QuestionKind.Text },
	];

	[Fact]
	public void Form_answers_keep_the_order_of_the_options_and_skip_empty_ones()
	{
		var form = Form();
		var answers = FormRules.Validate(form,
		[
			new FormAnswerInput { QuestionId = form[0].Id, Options = ["Sí"] },
			new FormAnswerInput { QuestionId = form[1].Id, Options = ["Ninguna", " Vegana ", "Vegana"] },
			new FormAnswerInput { QuestionId = form[2].Id, Text = "   " },
		]);
		Assert.Equal(2, answers.Count);
		Assert.Equal(["Vegana", "Ninguna"], answers[1].Options);
		Assert.Equal("Vegana, Ninguna", FormRules.AnswerText(answers[1].Text, answers[1].Options));
	}

	[Fact]
	public void Form_answers_are_rejected_when_required_missing_or_out_of_the_options()
	{
		var form = Form();
		var missing = Assert.Throws<ValidationRuleException>(() => FormRules.Validate(form, []));
		Assert.Equal(ErrorCodes.Wall.AnswerRequired, missing.Code);
		Assert.Throws<ValidationRuleException>(() => FormRules.Validate(form, [new FormAnswerInput { QuestionId = form[0].Id, Options = ["Sí", "No"] }]));
		Assert.Throws<ValidationRuleException>(() => FormRules.Validate(form, [new FormAnswerInput { QuestionId = form[0].Id, Options = ["Quizás"] }]));
		Assert.Throws<ValidationRuleException>(() => FormRules.Validate(form, [new FormAnswerInput { QuestionId = form[0].Id, Text = "Sí" }]));
		Assert.Throws<ValidationRuleException>(() => FormRules.Validate(form, [new FormAnswerInput { QuestionId = Guid.NewGuid(), Text = "x" }]));
	}

	[Fact]
	public void Questions_are_compared_by_text_kind_options_and_required()
	{
		var form = Form();
		var same = form.Select(q => new PostQuestionInput { Text = q.Text + " ", Kind = q.Kind.ToString(), Options = [.. q.Options], IsRequired = q.IsRequired }).ToList();
		Assert.True(FormRules.SameQuestions(form, same));
		same[1].Options.Add("Kosher");
		Assert.False(FormRules.SameQuestions(form, same));
	}

	[Theory]
	[InlineData("Fiesta de fin de año: ¡viernes 19!", "fiesta-de-fin-de-ano-viernes-19")]
	[InlineData("???", "publicacion")]
	public void Export_file_name_uses_a_slug_of_the_title(string title, string slug)
	{
		Assert.Equal(slug, WallExport.Slug(title));
	}

	[Theory]
	[InlineData("Ana Pérez", "AP")]
	[InlineData("ana", "AN")]
	[InlineData("María José de la Fuente", "MF")]
	[InlineData("", "?")]
	public void Initials_for_the_avatar(string name, string expected)
	{
		Assert.Equal(expected, ChannelRules.Initials(name));
	}

	[Theory]
	[InlineData("👍", true)]
	[InlineData("❤️", true)]
	[InlineData("👩‍💻", true)]
	[InlineData("a", false)]
	[InlineData("<b>", false)]
	[InlineData("🎉 ", false)]
	[InlineData("", false)]
	public void Reactions_must_be_emojis(string emoji, bool valid)
	{
		Assert.Equal(valid, ReactionRules.IsValidEmoji(emoji));
	}

	[Fact]
	public void Reactions_are_grouped_by_emoji_with_who_and_mine()
	{
		var me = Guid.NewGuid();
		var target = Guid.NewGuid();
		var summary = ReactionRules.Summarize(
			[new ReactionRow(target, "👍", me, "Yo"), new ReactionRow(target, "🎉", Guid.NewGuid(), "Ana"), new ReactionRow(target, "👍", Guid.NewGuid(), "Juan")], me)[target];
		Assert.Equal(["👍", "🎉"], summary.Select(s => s.Emoji));
		Assert.Equal(2, summary[0].Count);
		Assert.True(summary[0].ReactedByMe);
		Assert.Equal(["Yo", "Juan"], summary[0].Users);
		Assert.False(summary[1].ReactedByMe);
	}

	[Fact]
	public void Comment_tree_has_one_level_and_keeps_deleted_roots_only_with_replies()
	{
		var post = Guid.NewGuid();
		var author = new User { DisplayName = "Ana", UserName = "ana" };
		Comment C(Guid? parent = null, bool deleted = false) => new() { PostId = post, ParentCommentId = parent, AuthorUser = author, Body = "x", DeletedAt = deleted ? DateTimeOffset.UtcNow : null };
		var root = C();
		var deletedWithReply = C(deleted: true);
		var deletedAlone = C(deleted: true);
		var reply = C(root.Id);
		var replyOfDeleted = C(deletedWithReply.Id);
		var deletedReply = C(root.Id, deleted: true);

		var tree = CommentTree.Build([root, deletedWithReply, deletedAlone, reply, replyOfDeleted, deletedReply],
			c => new CommentDto(c.Id, c.PostId, c.ParentCommentId, new AuthorDto(Guid.Empty, "", "", ""), c.Body, default, null, c.DeletedAt is not null, [], false, false, []));

		Assert.Equal([root.Id, deletedWithReply.Id], tree.Select(t => t.Id));
		Assert.Equal([reply.Id], tree[0].Replies.Select(r => r.Id));
		Assert.Equal([replyOfDeleted.Id], tree[1].Replies.Select(r => r.Id));
	}

	[Theory]
	[InlineData("image/png", true)]
	[InlineData("image/jpeg", true)]
	[InlineData("image/svg+xml", false)]
	[InlineData("text/html", false)]
	[InlineData(null, false)]
	public void Only_raster_images_are_previewed(string? contentType, bool previewable)
	{
		Assert.Equal(previewable, AttachmentRules.IsPreviewableImage(contentType));
	}

	[Theory]
	[InlineData("../../etc/passwd", "passwd")]
	[InlineData("C:\\temp\\informe.pdf", "informe.pdf")]
	[InlineData("<script>.txt", "script.txt")]
	[InlineData("", "archivo")]
	public void File_names_lose_paths_and_markup(string name, string expected)
	{
		Assert.Equal(expected, FileStorage.SafeName(name));
	}

	[Theory]
	[InlineData("2026-12-15T07:59:00-03:00", null, false)]
	[InlineData("2026-12-15T08:00:00-03:00", null, true)]
	[InlineData("2026-12-15T09:00:00-03:00", "2026-12-15T08:05:00-03:00", false)]
	[InlineData("2026-12-16T08:30:00-03:00", "2026-12-15T08:05:00-03:00", true)]
	[InlineData("2026-12-16T07:30:00-03:00", "2026-12-15T08:05:00-03:00", false)]
	public void Digest_is_due_once_per_local_day_after_the_hour(string now, string? lastSent, bool due)
	{
		Assert.Equal(due, DigestSchedule.IsDue(DateTimeOffset.Parse(now), 8, lastSent is null ? null : DateTimeOffset.Parse(lastSent)));
	}

	[Fact]
	public void Unknown_time_zone_falls_back_to_utc()
	{
		Assert.Equal(TimeZoneInfo.Utc, DigestSchedule.TimeZone("No/Existe"));
		Assert.NotEqual(TimeZoneInfo.Utc, DigestSchedule.TimeZone("America/Argentina/Buenos_Aires"));
	}

	[Fact]
	public void Notification_links_point_to_the_post_in_the_wall()
	{
		var channel = Guid.NewGuid();
		var post = Guid.NewGuid();
		Assert.Equal($"/wall?channel={channel}&post={post}", WallRoutes.Post(channel, post));
	}
}
