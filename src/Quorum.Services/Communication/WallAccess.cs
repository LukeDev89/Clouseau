using Quorum.Contracts.Errors;
using Quorum.Contracts.Security;
using Quorum.Model.Communication;
using Quorum.Model.People;
using Quorum.Model.Security;

namespace Quorum.Services.Communication;

/// <summary>
/// Who is looking at the wall: permissions plus the teams whose wall the user sees (current member or lead) and the teams the user leads.
/// </summary>
public sealed record WallViewer(
	Guid UserId,
	Guid? PersonId,
	bool IsAdministrator,
	IReadOnlySet<string> Permissions,
	IReadOnlySet<Guid> TeamIds,
	IReadOnlySet<Guid> LedTeamIds)
{
	public bool Has(string permission) => IsAdministrator || Permissions.Contains(permission);

	public bool CanModerate => Has(QuorumPermissions.Wall.Moderate);

	/// <summary>HR (and the administrator): publishes, edits, pins, removes and exports the announcements.</summary>
	public bool CanAnnounce => Has(QuorumPermissions.Wall.Announce);

	/// <summary>Comment and react (everybody with the collaborator permissions).</summary>
	public bool CanParticipate => Has(QuorumPermissions.Wall.Post);

	public bool Leads(Guid? teamId) => IsAdministrator || teamId is { } t && LedTeamIds.Contains(t);
}

/// <summary>
/// Pure rules of the wall (unit tested). Announcements: everybody reads and comments; HR (Wall.Announce) publishes, edits, pins, removes and
/// exports. Team wall: only the current members and the lead read and comment; the lead (and the administrator) publishes.
/// </summary>
public static class ChannelRules
{
	/// <summary>Announcements: everybody. Team: current members and the lead. The administrator sees every team.</summary>
	public static bool CanSee(WallViewer viewer, ChannelKind kind, Guid? teamId) => kind switch
	{
		ChannelKind.Announcements => true,
		ChannelKind.Team => viewer.IsAdministrator || teamId is { } t && viewer.TeamIds.Contains(t),
		_ => false,
	};

	/// <summary>Publishing: announcements need Wall.Announce; a team wall, being its lead (or the administrator). Never in archived channels.</summary>
	public static bool CanPost(WallViewer viewer, ChannelKind kind, Guid? teamId, bool isArchived) =>
		!isArchived && kind switch
		{
			ChannelKind.Announcements => viewer.CanAnnounce,
			ChannelKind.Team => viewer.Leads(teamId),
			_ => false,
		};

	/// <summary>Comment, react and answer forms: whoever sees the channel and has Wall.Post, while the channel is open.</summary>
	public static bool CanComment(WallViewer viewer, ChannelKind kind, Guid? teamId, bool isArchived) =>
		!isArchived && viewer.CanParticipate && CanSee(viewer, kind, teamId);

	/// <summary>Edit a post: any HR person edits the announcements; on a team wall, the author.</summary>
	public static bool CanEdit(WallViewer viewer, ChannelKind kind, Guid authorUserId, bool isArchived) =>
		!isArchived && (kind == ChannelKind.Announcements ? viewer.CanAnnounce : authorUserId == viewer.UserId);

	/// <summary>Remove a post (logical delete): HR the announcements; on a team wall the author, the lead or a moderator.</summary>
	public static bool CanDelete(WallViewer viewer, ChannelKind kind, Guid? teamId, Guid authorUserId) =>
		kind == ChannelKind.Announcements ? viewer.CanAnnounce : authorUserId == viewer.UserId || viewer.Leads(teamId) || viewer.CanModerate;

	/// <summary>Remove a comment: its author, a moderator, HR on the announcements or the lead on the team wall.</summary>
	public static bool CanDeleteComment(WallViewer viewer, ChannelKind kind, Guid? teamId, Guid authorUserId) =>
		authorUserId == viewer.UserId || viewer.CanModerate || (kind == ChannelKind.Announcements ? viewer.CanAnnounce : viewer.Leads(teamId));

	/// <summary>Only announcements are pinned, by HR.</summary>
	public static bool CanPin(WallViewer viewer, ChannelKind kind) => kind == ChannelKind.Announcements && viewer.CanAnnounce;

	/// <summary>The Excel of comments and answers: announcements, by HR.</summary>
	public static bool CanExport(WallViewer viewer, ChannelKind kind) => kind == ChannelKind.Announcements && viewer.CanAnnounce;

	/// <summary>Only team channels can be archived, by a moderator.</summary>
	public static bool CanArchive(WallViewer viewer, ChannelKind kind) => viewer.CanModerate && kind == ChannelKind.Team;

	public static bool IsCurrent(DateOnly from, DateOnly? to, DateOnly today) => from <= today && (to is null || to >= today);

	/// <summary>Teams of a person: current memberships plus the teams the person leads.</summary>
	public static IReadOnlySet<Guid> TeamsOf(Guid personId, DateOnly today,
		IEnumerable<(Guid TeamId, Guid PersonId, DateOnly From, DateOnly? To)> members, IEnumerable<(Guid TeamId, Guid? LeadPersonId)> teams) =>
		members.Where(m => m.PersonId == personId && IsCurrent(m.From, m.To, today)).Select(m => m.TeamId)
			.Concat(teams.Where(t => t.LeadPersonId == personId).Select(t => t.TeamId))
			.ToHashSet();

	/// <summary>Initials for the avatar ("Ana Pérez" gives "AP").</summary>
	public static string Initials(string? name)
	{
		var parts = (name ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
		return parts.Length switch
		{
			0 => "?",
			1 => parts[0][..Math.Min(2, parts[0].Length)].ToUpperInvariant(),
			_ => string.Concat(char.ToUpperInvariant(parts[0][0]), char.ToUpperInvariant(parts[^1][0])),
		};
	}
}

/// <summary>Builds <see cref="WallViewer"/>s and resolves channels with the visibility rules.</summary>
public interface IWallAccess
{
	/// <summary>Viewer of the current request (cached per request).</summary>
	Task<WallViewer> CurrentAsync(CancellationToken cancellationToken = default);

	/// <summary>Viewer of any user (hub, notifications, digest). Null if the user does not exist or is inactive.</summary>
	Task<WallViewer?> ForUserAsync(Guid userId, CancellationToken cancellationToken = default);

	/// <summary>Channel the viewer can see: 404 if it does not exist, 403 if it is not visible.</summary>
	Task<Channel> VisibleChannelAsync(WallViewer viewer, Guid channelId, CancellationToken cancellationToken = default);

	/// <summary>Channels the viewer can see (query to compose).</summary>
	IQueryable<Channel> VisibleChannels(WallViewer viewer);

	/// <summary>Active users that can see the channel (audience of announcements and members list).</summary>
	IQueryable<User> Audience(Channel channel);
}

public sealed class WallAccess(QuorumDbContext db, ICurrentUser currentUser, TimeProvider clock) : IWallAccess
{
	private WallViewer? _current;

	private DateOnly Today => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

	public async Task<WallViewer> CurrentAsync(CancellationToken cancellationToken = default)
	{
		if (_current is not null)
			return _current;
		if (currentUser.UserId is not { } userId)
			throw new ForbiddenException();
		var (teams, led) = await MembershipsAsync(currentUser.PersonId, cancellationToken);
		_current = new WallViewer(userId, currentUser.PersonId, currentUser.IsAdministrator,
			currentUser.Permissions.ToHashSet(StringComparer.Ordinal), teams, led);
		return _current;
	}

	public async Task<WallViewer?> ForUserAsync(Guid userId, CancellationToken cancellationToken = default)
	{
		var user = await db.Set<User>().AsNoTracking()
			.Where(u => u.Id == userId && u.IsActive)
			.Select(u => new
			{
				u.PersonId,
				IsAdmin = u.UserRoles.Any(r => r.Role.Name == QuorumPermissions.Roles.Administrator),
				Permissions = u.UserRoles.SelectMany(r => r.Role.Permissions.Select(p => p.Permission)).ToList(),
			})
			.FirstOrDefaultAsync(cancellationToken);
		if (user is null)
			return null;
		var (teams, led) = await MembershipsAsync(user.PersonId, cancellationToken);
		var permissions = user.IsAdmin ? QuorumPermissions.All.ToHashSet(StringComparer.Ordinal) : user.Permissions.ToHashSet(StringComparer.Ordinal);
		return new WallViewer(userId, user.PersonId, user.IsAdmin, permissions, teams, led);
	}

	public async Task<Channel> VisibleChannelAsync(WallViewer viewer, Guid channelId, CancellationToken cancellationToken = default)
	{
		var channel = await db.Set<Channel>().Include(c => c.Team)
			.FirstOrDefaultAsync(c => c.Id == channelId, cancellationToken) ?? throw new NotFoundException();
		if (!ChannelRules.CanSee(viewer, channel.Kind, channel.TeamId))
			throw new ForbiddenException(ErrorCodes.Wall.ChannelNotVisible);
		return channel;
	}

	public IQueryable<Channel> VisibleChannels(WallViewer viewer)
	{
		var channels = db.Set<Channel>().AsQueryable();
		if (viewer.IsAdministrator)
			return channels;
		var teams = viewer.TeamIds.ToList();
		return channels.Where(c => c.Kind == ChannelKind.Announcements
			|| (c.Kind == ChannelKind.Team && c.TeamId != null && teams.Contains(c.TeamId.Value)));
	}

	public IQueryable<User> Audience(Channel channel)
	{
		var users = db.Set<User>().Where(u => u.IsActive);
		var today = Today;
		switch (channel.Kind)
		{
			case ChannelKind.Team when channel.TeamId is { } teamId:
				var lead = db.Set<Team>().Where(t => t.Id == teamId).Select(t => t.LeadPersonId);
				var members = db.Set<TeamMember>().Where(m => m.TeamId == teamId && m.From <= today && (m.To == null || m.To >= today)).Select(m => (Guid?)m.PersonId);
				return users.Where(u => u.PersonId != null && (members.Contains(u.PersonId) || lead.Contains(u.PersonId)));
			case ChannelKind.Team:
				return users.Where(_ => false);
			default:
				return users;
		}
	}

	private async Task<(IReadOnlySet<Guid> Teams, IReadOnlySet<Guid> Led)> MembershipsAsync(Guid? personId, CancellationToken cancellationToken)
	{
		if (personId is not { } me)
			return (new HashSet<Guid>(), new HashSet<Guid>());
		var members = (await db.Set<TeamMember>().AsNoTracking().Where(m => m.PersonId == me)
			.Select(m => new { m.TeamId, m.PersonId, m.From, m.To }).ToListAsync(cancellationToken))
			.Select(m => (m.TeamId, m.PersonId, m.From, m.To));
		var led = (await db.Set<Team>().AsNoTracking().Where(t => t.LeadPersonId == me && t.IsActive).Select(t => new { t.Id, t.LeadPersonId }).ToListAsync(cancellationToken))
			.Select(t => (t.Id, t.LeadPersonId)).ToList();
		return (ChannelRules.TeamsOf(me, Today, members, led), led.Select(t => t.Id).ToHashSet());
	}
}
