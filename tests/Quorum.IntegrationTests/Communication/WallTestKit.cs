using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Quorum.Contracts.Common;
using Quorum.Contracts.Communication;
using Quorum.Contracts.Security;
using Quorum.Model.Communication;
using Quorum.Model.People;
using Quorum.Model.Security;
using Quorum.Testing;

namespace Quorum.IntegrationTests.Communication;

/// <summary>A user of the tests with its session.</summary>
public sealed record WallUser(HttpClient Client, User User, Person? Person, string AccessToken);

/// <summary>Helpers of the wall tests: users with session, channels and posts through the API.</summary>
public static class WallTestKit
{
	/// <summary>
	/// Removes the team and project channels (and their content) the tests opened: the database is shared by the whole collection and
	/// other suites (the seed) expect only the two default channels.
	/// </summary>
	public static Task RemoveTeamAndProjectChannelsAsync(QuorumApiFactory api) => api.WithDbAsync(async db =>
	{
		var channelIds = await db.Set<Channel>().Where(c => c.Kind == ChannelKind.Team || c.Kind == ChannelKind.Project).Select(c => c.Id).ToListAsync();
		if (channelIds.Count == 0)
			return;
		var postIds = await db.Set<Post>().Where(p => channelIds.Contains(p.ChannelId)).Select(p => p.Id).ToListAsync();
		var commentIds = await db.Set<Comment>().Where(c => postIds.Contains(c.PostId)).Select(c => c.Id).ToListAsync();
		var targets = postIds.Concat(commentIds).ToList();
		await db.Set<Reaction>().Where(r => targets.Contains(r.TargetId)).ExecuteDeleteAsync();
		await db.Set<Mention>().Where(m => targets.Contains(m.TargetId)).ExecuteDeleteAsync();
		await db.Set<Comment>().Where(c => commentIds.Contains(c.Id) && c.ParentCommentId != null).ExecuteDeleteAsync();
		await db.Set<Comment>().Where(c => commentIds.Contains(c.Id)).ExecuteDeleteAsync();
		await db.Set<Post>().Where(p => postIds.Contains(p.Id)).ExecuteDeleteAsync();
		await db.Set<Channel>().Where(c => channelIds.Contains(c.Id)).ExecuteDeleteAsync();
	});

	public static async Task<WallUser> UserAsync(QuorumApiFactory api, params string[] roles)
	{
		var (person, user) = await api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: roles));
		var (client, login) = await api.LoginAsync(user.UserName, TestData.DefaultPassword);
		return new WallUser(client, user, person, login.AccessToken);
	}

	/// <summary>Active user with a role that has no permissions at all (only a session).</summary>
	public static async Task<WallUser> UserWithoutPermissionsAsync(QuorumApiFactory api)
	{
		var roleName = TestData.Unique("SinPermisos");
		await api.WithDbAsync(async db =>
		{
			db.Add(new Role { Name = roleName });
			await db.SaveChangesAsync();
		});
		var user = await api.WithDbAsync(db => TestData.UserAsync(db, roles: roleName));
		var (client, login) = await api.LoginAsync(user.UserName, TestData.DefaultPassword);
		return new WallUser(client, user, null, login.AccessToken);
	}

	public static async Task<WallUser> AdminAsync(QuorumApiFactory api)
	{
		var admin = await api.WithDbAsync(db => TestData.UserAsync(db, roles: QuorumPermissions.Roles.Administrator));
		var (client, login) = await api.LoginAsync(admin.UserName, TestData.DefaultPassword);
		return new WallUser(client, admin, null, login.AccessToken);
	}

	public static async Task<Guid> ChannelIdAsync(QuorumApiFactory api, ChannelKind kind) =>
		await api.WithDbAsync(db => db.Set<Channel>().Where(c => c.Kind == kind).OrderBy(c => c.CreatedAt).Select(c => c.Id).FirstAsync());

	public static async Task<PostDto> PostAsync(HttpClient client, Guid channelId, string body, string? title = null, bool announcement = false, List<Guid>? files = null)
	{
		var response = await client.PostAsJsonAsync("/api/communication/posts", new CreatePostRequest
		{
			ChannelId = channelId, Body = body, Title = title, IsAnnouncement = announcement, AttachmentFileIds = files ?? [],
		});
		if (!response.IsSuccessStatusCode)
			throw new InvalidOperationException($"Post failed: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
		return (await response.Content.ReadFromJsonAsync<PostDto>())!;
	}

	public static async Task<List<Notification>> NotificationsAsync(QuorumApiFactory api, Guid userId, string kind) =>
		await api.WithDbAsync(db => db.Set<Notification>().AsNoTracking().Where(n => n.UserId == userId && n.Kind == kind).ToListAsync());

	public static async Task<PagedResult<PostDto>> FeedAsync(HttpClient client, Guid? channelId = null, int pageSize = 50) =>
		(await client.GetFromJsonAsync<PagedResult<PostDto>>($"/api/communication/feed?pageSize={pageSize}" + (channelId is { } id ? $"&channelId={id}" : string.Empty)))!;

	/// <summary>Moves the shared clock forward and back (posts and read marks compare instants).</summary>
	public static async Task WithClockAdvancedAsync(QuorumApiFactory api, TimeSpan by, Func<Task> action)
	{
		api.Clock.Advance(by);
		try
		{
			await action();
		}
		finally
		{
			api.Clock.Advance(-by);
		}
	}
}
