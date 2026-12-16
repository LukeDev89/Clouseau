using Quorum.Contracts.Errores;
using Quorum.Contracts.Seguridad;
using Quorum.Model.Comunicacion;
using Quorum.Model.Personas;
using Quorum.Model.Proyectos;
using Quorum.Model.Seguridad;

namespace Quorum.Services.Comunicacion;

/// <summary>
/// Who is looking at the wall: permissions plus the teams and projects whose channels the user can see (current member or lead of the
/// team; current assignee or manager of the project).
/// </summary>
public sealed record WallViewer(
	Guid UserId,
	Guid? PersonId,
	bool IsAdministrator,
	IReadOnlySet<string> Permissions,
	IReadOnlySet<Guid> TeamIds,
	IReadOnlySet<Guid> ProjectIds)
{
	public bool Has(string permission) => IsAdministrator || Permissions.Contains(permission);

	public bool CanModerate => Has(QuorumPermissions.Muro.Moderar);

	public bool CanAnnounce => Has(QuorumPermissions.Muro.Anunciar);

	public bool CanPin => CanModerate || CanAnnounce;
}

/// <summary>Pure channel rules (unit tested).</summary>
public static class ChannelRules
{
	/// <summary>
	/// General and Announcements: everybody. Team: current members and the lead. Project: current assignees and the manager. The
	/// Administrator sees every channel.
	/// </summary>
	public static bool CanSee(WallViewer viewer, ChannelKind kind, Guid? teamId, Guid? projectId) => kind switch
	{
		ChannelKind.General or ChannelKind.Announcements => true,
		_ when viewer.IsAdministrator => true,
		ChannelKind.Team => teamId is { } t && viewer.TeamIds.Contains(t),
		ChannelKind.Project => projectId is { } p && viewer.ProjectIds.Contains(p),
		_ => false,
	};

	/// <summary>Publishing needs Muro.Publicar, an open channel and, in Announcements, Muro.Anunciar.</summary>
	public static bool CanPost(WallViewer viewer, ChannelKind kind, bool isArchived) =>
		!isArchived && viewer.Has(QuorumPermissions.Muro.Publicar) && (kind != ChannelKind.Announcements || viewer.CanAnnounce);

	/// <summary>Only team and project channels can be archived, by a moderator.</summary>
	public static bool CanArchive(WallViewer viewer, ChannelKind kind) =>
		viewer.CanModerate && kind is ChannelKind.Team or ChannelKind.Project;

	public static bool IsCurrent(DateOnly from, DateOnly? to, DateOnly today) => from <= today && (to is null || to >= today);

	/// <summary>Teams of a person: current memberships plus the teams the person leads.</summary>
	public static IReadOnlySet<Guid> TeamsOf(Guid personId, DateOnly today,
		IEnumerable<(Guid TeamId, Guid PersonId, DateOnly From, DateOnly? To)> members, IEnumerable<(Guid TeamId, Guid? LeadPersonId)> teams) =>
		members.Where(m => m.PersonId == personId && IsCurrent(m.From, m.To, today)).Select(m => m.TeamId)
			.Concat(teams.Where(t => t.LeadPersonId == personId).Select(t => t.TeamId))
			.ToHashSet();

	/// <summary>Projects of a person: current assignments plus the projects the person manages.</summary>
	public static IReadOnlySet<Guid> ProjectsOf(Guid personId, DateOnly today,
		IEnumerable<(Guid ProjectId, Guid PersonId, DateOnly From, DateOnly? To)> assignments, IEnumerable<(Guid ProjectId, Guid? ManagerPersonId)> projects) =>
		assignments.Where(a => a.PersonId == personId && IsCurrent(a.From, a.To, today)).Select(a => a.ProjectId)
			.Concat(projects.Where(p => p.ManagerPersonId == personId).Select(p => p.ProjectId))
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
		var (teams, projects) = await MembershipsAsync(currentUser.PersonId, cancellationToken);
		_current = new WallViewer(userId, currentUser.PersonId, currentUser.IsAdministrator,
			currentUser.Permissions.ToHashSet(StringComparer.Ordinal), teams, projects);
		return _current;
	}

	public async Task<WallViewer?> ForUserAsync(Guid userId, CancellationToken cancellationToken = default)
	{
		var user = await db.Set<User>().AsNoTracking()
			.Where(u => u.Id == userId && u.IsActive)
			.Select(u => new
			{
				u.PersonId,
				IsAdmin = u.UserRoles.Any(r => r.Role.Name == QuorumPermissions.Roles.Administrador),
				Permissions = u.UserRoles.SelectMany(r => r.Role.Permissions.Select(p => p.Permission)).ToList(),
			})
			.FirstOrDefaultAsync(cancellationToken);
		if (user is null)
			return null;
		var (teams, projects) = await MembershipsAsync(user.PersonId, cancellationToken);
		var permissions = user.IsAdmin ? QuorumPermissions.All.ToHashSet(StringComparer.Ordinal) : user.Permissions.ToHashSet(StringComparer.Ordinal);
		return new WallViewer(userId, user.PersonId, user.IsAdmin, permissions, teams, projects);
	}

	public async Task<Channel> VisibleChannelAsync(WallViewer viewer, Guid channelId, CancellationToken cancellationToken = default)
	{
		var channel = await db.Set<Channel>().Include(c => c.Team).Include(c => c.Project)
			.FirstOrDefaultAsync(c => c.Id == channelId, cancellationToken) ?? throw new NotFoundException("El canal no existe.");
		if (!ChannelRules.CanSee(viewer, channel.Kind, channel.TeamId, channel.ProjectId))
			throw new ForbiddenException("No participás de este canal.", ErrorCodes.Wall.ChannelNotVisible);
		return channel;
	}

	public IQueryable<Channel> VisibleChannels(WallViewer viewer)
	{
		var channels = db.Set<Channel>().AsQueryable();
		if (viewer.IsAdministrator)
			return channels;
		var teams = viewer.TeamIds.ToList();
		var projects = viewer.ProjectIds.ToList();
		return channels.Where(c => c.Kind == ChannelKind.General || c.Kind == ChannelKind.Announcements
			|| (c.Kind == ChannelKind.Team && c.TeamId != null && teams.Contains(c.TeamId.Value))
			|| (c.Kind == ChannelKind.Project && c.ProjectId != null && projects.Contains(c.ProjectId.Value)));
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
			case ChannelKind.Project when channel.ProjectId is { } projectId:
				var manager = db.Set<Project>().Where(p => p.Id == projectId).Select(p => p.ManagerPersonId);
				var assigned = db.Set<ProjectAssignment>().Where(a => a.ProjectId == projectId && a.From <= today && (a.To == null || a.To >= today)).Select(a => (Guid?)a.PersonId);
				return users.Where(u => u.PersonId != null && (assigned.Contains(u.PersonId) || manager.Contains(u.PersonId)));
			case ChannelKind.Team or ChannelKind.Project:
				return users.Where(_ => false);
			default:
				return users;
		}
	}

	private async Task<(IReadOnlySet<Guid> Teams, IReadOnlySet<Guid> Projects)> MembershipsAsync(Guid? personId, CancellationToken cancellationToken)
	{
		if (personId is not { } me)
			return (new HashSet<Guid>(), new HashSet<Guid>());
		var today = Today;
		var members = (await db.Set<TeamMember>().AsNoTracking().Where(m => m.PersonId == me)
			.Select(m => new { m.TeamId, m.PersonId, m.From, m.To }).ToListAsync(cancellationToken))
			.Select(m => (m.TeamId, m.PersonId, m.From, m.To));
		var led = (await db.Set<Team>().AsNoTracking().Where(t => t.LeadPersonId == me).Select(t => new { t.Id, t.LeadPersonId }).ToListAsync(cancellationToken))
			.Select(t => (t.Id, t.LeadPersonId));
		var assignments = (await db.Set<ProjectAssignment>().AsNoTracking().Where(a => a.PersonId == me)
			.Select(a => new { a.ProjectId, a.PersonId, a.From, a.To }).ToListAsync(cancellationToken))
			.Select(a => (a.ProjectId, a.PersonId, a.From, a.To));
		var managed = (await db.Set<Project>().AsNoTracking().Where(p => p.ManagerPersonId == me).Select(p => new { p.Id, p.ManagerPersonId }).ToListAsync(cancellationToken))
			.Select(p => (p.Id, p.ManagerPersonId));
		return (ChannelRules.TeamsOf(me, today, members, led), ChannelRules.ProjectsOf(me, today, assignments, managed));
	}
}
