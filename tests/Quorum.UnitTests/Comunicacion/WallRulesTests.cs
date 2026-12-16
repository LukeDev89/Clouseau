using Quorum.Contracts.Comunicacion;
using Quorum.Contracts.Seguridad;
using Quorum.Model.Comunicacion;
using Quorum.Model.Seguridad;
using Quorum.Services.Comunicacion;
using Quorum.Services.Sistema;

namespace Quorum.UnitTests.Comunicacion;

public class WallRulesTests
{
	private static readonly Guid Team = Guid.NewGuid();
	private static readonly Guid Project = Guid.NewGuid();

	private static WallViewer Viewer(bool admin = false, string[]? permissions = null, Guid[]? teams = null, Guid[]? projects = null) =>
		new(Guid.NewGuid(), Guid.NewGuid(), admin, (permissions ?? [QuorumPermissions.Muro.Publicar]).ToHashSet(), (teams ?? []).ToHashSet(), (projects ?? []).ToHashSet());

	[Fact]
	public void Everybody_sees_general_and_announcements()
	{
		var v = Viewer(permissions: []);
		Assert.True(ChannelRules.CanSee(v, ChannelKind.General, null, null));
		Assert.True(ChannelRules.CanSee(v, ChannelKind.Announcements, null, null));
	}

	[Fact]
	public void Team_and_project_channels_need_membership_or_administrator()
	{
		var member = Viewer(teams: [Team], projects: [Project]);
		var outsider = Viewer();
		var admin = Viewer(admin: true);
		Assert.True(ChannelRules.CanSee(member, ChannelKind.Team, Team, null));
		Assert.True(ChannelRules.CanSee(member, ChannelKind.Project, null, Project));
		Assert.False(ChannelRules.CanSee(outsider, ChannelKind.Team, Team, null));
		Assert.False(ChannelRules.CanSee(outsider, ChannelKind.Project, null, Project));
		Assert.False(ChannelRules.CanSee(member, ChannelKind.Team, null, null));
		Assert.True(ChannelRules.CanSee(admin, ChannelKind.Team, Team, null));
	}

	[Fact]
	public void Posting_needs_the_permission_an_open_channel_and_announce_in_announcements()
	{
		var collaborator = Viewer();
		var hr = Viewer(permissions: [QuorumPermissions.Muro.Publicar, QuorumPermissions.Muro.Anunciar]);
		var reader = Viewer(permissions: []);
		Assert.True(ChannelRules.CanPost(collaborator, ChannelKind.General, false));
		Assert.False(ChannelRules.CanPost(collaborator, ChannelKind.Announcements, false));
		Assert.True(ChannelRules.CanPost(hr, ChannelKind.Announcements, false));
		Assert.False(ChannelRules.CanPost(collaborator, ChannelKind.Team, true));
		Assert.False(ChannelRules.CanPost(reader, ChannelKind.General, false));
	}

	[Fact]
	public void Only_moderators_archive_and_only_team_or_project_channels()
	{
		var moderator = Viewer(permissions: [QuorumPermissions.Muro.Moderar]);
		Assert.True(ChannelRules.CanArchive(moderator, ChannelKind.Team));
		Assert.True(ChannelRules.CanArchive(moderator, ChannelKind.Project));
		Assert.False(ChannelRules.CanArchive(moderator, ChannelKind.General));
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
	public void Projects_of_a_person_are_current_assignments_and_managed_projects()
	{
		var me = Guid.NewGuid();
		var assigned = Guid.NewGuid();
		var ended = Guid.NewGuid();
		var managed = Guid.NewGuid();
		var today = new DateOnly(2026, 12, 15);
		var projects = ChannelRules.ProjectsOf(me, today,
			[(assigned, me, new DateOnly(2026, 12, 15), new DateOnly(2026, 12, 15)), (ended, me, new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 14))],
			[(managed, me)]);
		Assert.Equal(new HashSet<Guid> { assigned, managed }, projects);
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
		Assert.Equal($"/muro?canal={channel}&post={post}", WallRoutes.Post(channel, post));
	}
}
