using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Quorum.Contracts.Comun;
using Quorum.Contracts.Comunicacion;
using Quorum.Contracts.Seguridad;
using Quorum.Model.Comunicacion;
using Quorum.Model.Personas;
using Quorum.Model.Seguridad;
using Quorum.Testing;

namespace Quorum.IntegrationTests.Comunicacion;

/// <summary>A user of the tests with its session.</summary>
public sealed record WallUser(HttpClient Client, User User, Person? Person, string AccessToken);

/// <summary>Helpers of the wall tests: users with session, channels and posts through the API.</summary>
public static class WallTestKit
{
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
		var admin = await api.WithDbAsync(db => TestData.UserAsync(db, roles: QuorumPermissions.Roles.Administrador));
		var (client, login) = await api.LoginAsync(admin.UserName, TestData.DefaultPassword);
		return new WallUser(client, admin, null, login.AccessToken);
	}

	public static async Task<Guid> ChannelIdAsync(QuorumApiFactory api, ChannelKind kind) =>
		await api.WithDbAsync(db => db.Set<Channel>().Where(c => c.Kind == kind).OrderBy(c => c.CreatedAt).Select(c => c.Id).FirstAsync());

	public static async Task<PostDto> PostAsync(HttpClient client, Guid channelId, string body, string? title = null, bool announcement = false, List<Guid>? files = null)
	{
		var response = await client.PostAsJsonAsync("/api/comunicacion/posts", new CreatePostRequest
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
		(await client.GetFromJsonAsync<PagedResult<PostDto>>($"/api/comunicacion/feed?pageSize={pageSize}" + (channelId is { } id ? $"&channelId={id}" : string.Empty)))!;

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
