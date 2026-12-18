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

	public Task DisposeAsync() => WallTestKit.RemoveTeamChannelsAsync(fixture.Api);

	private readonly QuorumApiFactory _api = fixture.Api;

	[Fact]
	public async Task Announcements_are_listed_for_everybody_and_only_hr_posts_there()
	{
		var user = await WallTestKit.UserAsync(_api);
		var hr = await WallTestKit.UserAsync(_api, QuorumPermissions.Roles.HumanResources);
		var channels = (await user.Client.GetFromJsonAsync<List<ChannelDto>>("/api/communication/channels"))!;
		var announcements = Assert.Single(channels, c => c.Kind == ChannelKinds.Announcements);
		Assert.False(announcements.CanPost);
		Assert.False(announcements.CanArchive);
		Assert.All(channels, c => Assert.Contains(c.Kind, new[] { ChannelKinds.Announcements, ChannelKinds.Team }));
		var forHr = (await hr.Client.GetFromJsonAsync<List<ChannelDto>>("/api/communication/channels"))!;
		Assert.True(Assert.Single(forHr, c => c.Kind == ChannelKinds.Announcements).CanPost);
	}

	[Fact]
	public async Task Team_channel_is_created_on_first_access_and_only_its_people_see_it()
	{
		var member = await WallTestKit.UserAsync(_api);
		var lead = await WallTestKit.UserAsync(_api, QuorumPermissions.Roles.ProjectManager);
		var outsider = await WallTestKit.UserAsync(_api);
		var team = await _api.WithDbAsync(db => TestData.TeamAsync(db, lead.Person!.Id, member.Person!.Id));

		// Before the first access the team shows up without channel (Id empty); only the lead can post.
		var before = (await member.Client.GetFromJsonAsync<List<ChannelDto>>("/api/communication/channels"))!;
		Assert.False(Assert.Single(before, c => c.TeamId == team.Id && c.Id == Guid.Empty).CanPost);
		var forLead = (await lead.Client.GetFromJsonAsync<List<ChannelDto>>("/api/communication/channels"))!;
		Assert.True(Assert.Single(forLead, c => c.TeamId == team.Id).CanPost);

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
	public async Task Only_moderators_archive_team_channels_and_archived_channels_reject_posts()
	{
		var (lead, members, channel) = await WallTestKit.TeamAsync(_api);
		var member = members[0];
		var admin = await WallTestKit.AdminAsync(_api);

		Assert.Equal(HttpStatusCode.Forbidden, (await member.Client.PostAsync($"/api/communication/channels/{channel.Id}/archive", null)).StatusCode);
		var archived = (await (await admin.Client.PostAsync($"/api/communication/channels/{channel.Id}/archive", null)).Content.ReadFromJsonAsync<ChannelDto>())!;
		Assert.True(archived.IsArchived);
		Assert.False(archived.CanPost);

		var response = await lead.Client.PostAsJsonAsync("/api/communication/posts", new CreatePostRequest { ChannelId = channel.Id, Body = "Hola" });
		await Problems.AssertProblemAsync(response, HttpStatusCode.Conflict, "wall.channelArchived");
		var list = (await member.Client.GetFromJsonAsync<List<ChannelDto>>("/api/communication/channels"))!;
		Assert.DoesNotContain(list, c => c.TeamId == channel.TeamId);
		var withArchived = (await member.Client.GetFromJsonAsync<List<ChannelDto>>("/api/communication/channels?includeArchived=true"))!;
		Assert.Contains(withArchived, c => c.Id == channel.Id && c.IsArchived);

		var announcements = await WallTestKit.ChannelIdAsync(_api, ChannelKind.Announcements);
		await Problems.AssertProblemAsync(await admin.Client.PostAsync($"/api/communication/channels/{announcements}/archive", null), HttpStatusCode.Conflict, "wall.cannotArchiveDefaultChannel");

		var restored = (await (await admin.Client.PostAsync($"/api/communication/channels/{channel.Id}/archive?archived=false", null)).Content.ReadFromJsonAsync<ChannelDto>())!;
		Assert.False(restored.IsArchived);
	}

	[Fact]
	public async Task Unread_count_drops_after_marking_the_channel_read()
	{
		var (lead, members, channel) = await WallTestKit.TeamAsync(_api);
		var reader = members[0];

		await WallTestKit.WithClockAdvancedAsync(_api, TimeSpan.FromMinutes(1), async () =>
		{
			await WallTestKit.PostAsync(lead.Client, channel.Id, "Primera");
			await WallTestKit.PostAsync(lead.Client, channel.Id, "Segunda");

			var unread = (await reader.Client.GetFromJsonAsync<ChannelDto>($"/api/communication/channels/{channel.Id}"))!;
			Assert.Equal(2, unread.UnreadCount);
			Assert.NotNull(unread.LastPostAt);
			// Own posts never count as unread.
			Assert.Equal(0, (await lead.Client.GetFromJsonAsync<ChannelDto>($"/api/communication/channels/{channel.Id}"))!.UnreadCount);

			Assert.Equal(HttpStatusCode.NoContent, (await reader.Client.PostAsync($"/api/communication/channels/{channel.Id}/read", null)).StatusCode);
			Assert.Equal(0, (await reader.Client.GetFromJsonAsync<ChannelDto>($"/api/communication/channels/{channel.Id}"))!.UnreadCount);
		});
	}

	[Fact]
	public async Task Mention_candidates_of_a_team_channel_are_its_people()
	{
		var (_, members, channel) = await WallTestKit.TeamAsync(_api);
		var member = members[0];
		var outsider = await WallTestKit.UserAsync(_api);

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
