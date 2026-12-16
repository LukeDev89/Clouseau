using System.Net;
using System.Net.Http.Json;
using Quorum.Contracts.Communication;
using Quorum.Contracts.Security;
using Quorum.IntegrationTests.Infrastructure;
using Quorum.Model.Communication;
using Quorum.Testing;

namespace Quorum.IntegrationTests.Communication;

[Collection(ApiCollection.Name)]
public class ChannelTests(ApiFixture fixture) : IAsyncLifetime
{
	public Task InitializeAsync() => Task.CompletedTask;

	public Task DisposeAsync() => WallTestKit.RemoveTeamAndProjectChannelsAsync(fixture.Api);

	private readonly QuorumApiFactory _api = fixture.Api;

	[Fact]
	public async Task Default_channels_are_listed_for_any_user()
	{
		var user = await WallTestKit.UserAsync(_api);
		var channels = (await user.Client.GetFromJsonAsync<List<ChannelDto>>("/api/communication/channels"))!;
		var general = Assert.Single(channels, c => c.Kind == ChannelKinds.General);
		var announcements = Assert.Single(channels, c => c.Kind == ChannelKinds.Announcements);
		Assert.True(general.CanPost);
		Assert.False(announcements.CanPost);
		Assert.False(general.CanArchive);
	}

	[Fact]
	public async Task Team_channel_is_created_on_first_access_and_only_its_people_see_it()
	{
		var member = await WallTestKit.UserAsync(_api);
		var lead = await WallTestKit.UserAsync(_api, QuorumPermissions.Roles.ProjectManager);
		var outsider = await WallTestKit.UserAsync(_api);
		var team = await _api.WithDbAsync(db => TestData.TeamAsync(db, lead.Person!.Id, member.Person!.Id));

		// Before the first access the team shows up without channel (Id empty).
		var before = (await member.Client.GetFromJsonAsync<List<ChannelDto>>("/api/communication/channels"))!;
		Assert.Contains(before, c => c.TeamId == team.Id && c.Id == Guid.Empty);

		var channel = (await member.Client.GetFromJsonAsync<ChannelDto>($"/api/communication/channels/team/{team.Id}"))!;
		Assert.NotEqual(Guid.Empty, channel.Id);
		Assert.Equal(team.Name, channel.Name);
		var again = (await lead.Client.GetFromJsonAsync<ChannelDto>($"/api/communication/channels/team/{team.Id}"))!;
		Assert.Equal(channel.Id, again.Id);

		await Problems.AssertProblemAsync(await outsider.Client.GetAsync($"/api/communication/channels/team/{team.Id}"), HttpStatusCode.Forbidden, "wall.channelNotVisible");
		await Problems.AssertProblemAsync(await outsider.Client.GetAsync($"/api/communication/feed?channelId={channel.Id}"), HttpStatusCode.Forbidden, "wall.channelNotVisible");
		var outsiderChannels = (await outsider.Client.GetFromJsonAsync<List<ChannelDto>>("/api/communication/channels"))!;
		Assert.DoesNotContain(outsiderChannels, c => c.TeamId == team.Id);

		var members = (await member.Client.GetFromJsonAsync<ChannelMembersDto>($"/api/communication/channels/{channel.Id}/members"))!;
		Assert.Equal(2, members.Total);
		Assert.Contains(members.Members, m => m.UserId == lead.User.Id);
		Assert.Contains(members.Members, m => m.UserId == member.User.Id);
	}

	[Fact]
	public async Task Project_channel_is_visible_to_assignees_manager_and_admin_only()
	{
		var assignee = await WallTestKit.UserAsync(_api);
		var manager = await WallTestKit.UserAsync(_api, QuorumPermissions.Roles.ProjectManager);
		var otherManager = await WallTestKit.UserAsync(_api, QuorumPermissions.Roles.ProjectManager);
		var admin = await WallTestKit.AdminAsync(_api);
		var project = await _api.WithDbAsync(db => TestData.ProjectAsync(db, manager.Person!.Id, assignee.Person!.Id));

		var channel = (await manager.Client.GetFromJsonAsync<ChannelDto>($"/api/communication/channels/project/{project.Id}"))!;
		Assert.Equal(ChannelKinds.Project, channel.Kind);
		Assert.Equal(HttpStatusCode.OK, (await assignee.Client.GetAsync($"/api/communication/channels/{channel.Id}")).StatusCode);
		Assert.Equal(HttpStatusCode.OK, (await admin.Client.GetAsync($"/api/communication/channels/{channel.Id}")).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await otherManager.Client.GetAsync($"/api/communication/channels/{channel.Id}")).StatusCode);
		Assert.Equal(HttpStatusCode.NotFound, (await manager.Client.GetAsync($"/api/communication/channels/project/{Guid.NewGuid()}")).StatusCode);
	}

	[Fact]
	public async Task Only_moderators_archive_team_channels_and_archived_channels_reject_posts()
	{
		var member = await WallTestKit.UserAsync(_api);
		var admin = await WallTestKit.AdminAsync(_api);
		var team = await _api.WithDbAsync(db => TestData.TeamAsync(db, null, member.Person!.Id));
		var channel = (await member.Client.GetFromJsonAsync<ChannelDto>($"/api/communication/channels/team/{team.Id}"))!;

		Assert.Equal(HttpStatusCode.Forbidden, (await member.Client.PostAsync($"/api/communication/channels/{channel.Id}/archive", null)).StatusCode);
		var archived = (await (await admin.Client.PostAsync($"/api/communication/channels/{channel.Id}/archive", null)).Content.ReadFromJsonAsync<ChannelDto>())!;
		Assert.True(archived.IsArchived);
		Assert.False(archived.CanPost);

		var response = await member.Client.PostAsJsonAsync("/api/communication/posts", new CreatePostRequest { ChannelId = channel.Id, Body = "Hola" });
		await Problems.AssertProblemAsync(response, HttpStatusCode.Conflict, "wall.channelArchived");
		var list = (await member.Client.GetFromJsonAsync<List<ChannelDto>>("/api/communication/channels"))!;
		Assert.DoesNotContain(list, c => c.TeamId == team.Id);
		var withArchived = (await member.Client.GetFromJsonAsync<List<ChannelDto>>("/api/communication/channels?includeArchived=true"))!;
		Assert.Contains(withArchived, c => c.Id == channel.Id && c.IsArchived);

		var general = await WallTestKit.ChannelIdAsync(_api, ChannelKind.General);
		await Problems.AssertProblemAsync(await admin.Client.PostAsync($"/api/communication/channels/{general}/archive", null), HttpStatusCode.Conflict, "wall.cannotArchiveDefaultChannel");

		var restored = (await (await admin.Client.PostAsync($"/api/communication/channels/{channel.Id}/archive?archived=false", null)).Content.ReadFromJsonAsync<ChannelDto>())!;
		Assert.False(restored.IsArchived);
	}

	[Fact]
	public async Task Unread_count_drops_after_marking_the_channel_read()
	{
		var reader = await WallTestKit.UserAsync(_api);
		var author = await WallTestKit.UserAsync(_api);
		var team = await _api.WithDbAsync(db => TestData.TeamAsync(db, null, reader.Person!.Id, author.Person!.Id));
		var channel = (await author.Client.GetFromJsonAsync<ChannelDto>($"/api/communication/channels/team/{team.Id}"))!;

		await WallTestKit.WithClockAdvancedAsync(_api, TimeSpan.FromMinutes(1), async () =>
		{
			await WallTestKit.PostAsync(author.Client, channel.Id, "Primera");
			await WallTestKit.PostAsync(author.Client, channel.Id, "Segunda");

			var unread = (await reader.Client.GetFromJsonAsync<ChannelDto>($"/api/communication/channels/{channel.Id}"))!;
			Assert.Equal(2, unread.UnreadCount);
			Assert.NotNull(unread.LastPostAt);
			// Own posts never count as unread.
			Assert.Equal(0, (await author.Client.GetFromJsonAsync<ChannelDto>($"/api/communication/channels/{channel.Id}"))!.UnreadCount);

			Assert.Equal(HttpStatusCode.NoContent, (await reader.Client.PostAsync($"/api/communication/channels/{channel.Id}/read", null)).StatusCode);
			Assert.Equal(0, (await reader.Client.GetFromJsonAsync<ChannelDto>($"/api/communication/channels/{channel.Id}"))!.UnreadCount);
		});
	}

	[Fact]
	public async Task Mention_candidates_of_a_team_channel_are_its_people()
	{
		var member = await WallTestKit.UserAsync(_api);
		var outsider = await WallTestKit.UserAsync(_api);
		var team = await _api.WithDbAsync(db => TestData.TeamAsync(db, null, member.Person!.Id));
		var channel = (await member.Client.GetFromJsonAsync<ChannelDto>($"/api/communication/channels/team/{team.Id}"))!;

		var inTeam = (await member.Client.GetFromJsonAsync<List<MentionCandidateDto>>($"/api/communication/mentions/candidates?channelId={channel.Id}&search={outsider.User.UserName}"))!;
		Assert.Empty(inTeam);
		var everyone = (await member.Client.GetFromJsonAsync<List<MentionCandidateDto>>($"/api/communication/mentions/candidates?search={outsider.User.UserName}"))!;
		Assert.Single(everyone, c => c.UserId == outsider.User.Id);
	}

	[Fact]
	public async Task Without_session_the_wall_answers_401()
	{
		Assert.Equal(HttpStatusCode.Unauthorized, (await _api.Anonymous().GetAsync("/api/communication/channels")).StatusCode);
	}
}
