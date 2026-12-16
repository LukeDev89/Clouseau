using Quorum.Contracts.Comunicacion;
using Quorum.Contracts.Errores;
using Quorum.Contracts.Seguridad;
using Quorum.Model.Comunicacion;
using Quorum.Model.Personas;
using Quorum.Model.Proyectos;
using Quorum.Model.Seguridad;
using Quorum.Services.Seguridad;

namespace Quorum.Services.Comunicacion;

/// <summary>Channels of the wall: list with unread counts, team/project channels created on demand, read marks, archive and members.</summary>
public interface IChannelService
{
	Task<IReadOnlyList<ChannelDto>> ListAsync(bool includeArchived, CancellationToken cancellationToken = default);
	Task<ChannelDto> GetAsync(Guid channelId, CancellationToken cancellationToken = default);
	Task<ChannelDto> TeamChannelAsync(Guid teamId, CancellationToken cancellationToken = default);
	Task<ChannelDto> ProjectChannelAsync(Guid projectId, CancellationToken cancellationToken = default);
	Task MarkReadAsync(Guid channelId, CancellationToken cancellationToken = default);
	Task<ChannelDto> SetArchivedAsync(Guid channelId, bool archived, CancellationToken cancellationToken = default);
	Task<ChannelMembersDto> MembersAsync(Guid channelId, int take, CancellationToken cancellationToken = default);
	Task<IReadOnlyList<MentionCandidateDto>> MentionCandidatesAsync(Guid? channelId, string? search, CancellationToken cancellationToken = default);

	/// <summary>Channel of the kind (team/project created if missing), without visibility checks: for system publications.</summary>
	Task<Channel> ResolveForSystemAsync(ChannelKind kind, Guid? teamId, Guid? projectId, CancellationToken cancellationToken = default);
}

public sealed class ChannelService(QuorumDbContext db, IWallAccess access, IAuditLogger audit, TimeProvider clock) : IChannelService
{
	public async Task<IReadOnlyList<ChannelDto>> ListAsync(bool includeArchived, CancellationToken cancellationToken = default)
	{
		var viewer = await access.CurrentAsync(cancellationToken);
		var query = access.VisibleChannels(viewer).AsNoTracking();
		if (!includeArchived)
			query = query.Where(c => !c.IsArchived);
		var channels = await query
			.Select(c => new ChannelRow(c.Id, c.Kind, c.Team != null ? c.Team.Name : c.Project != null ? c.Project.Name : c.Name, c.TeamId, c.ProjectId, c.IsArchived))
			.ToListAsync(cancellationToken);
		var stats = await StatsAsync(viewer, channels.Select(c => c.Id).ToList(), cancellationToken);
		var result = channels.Select(c => ToDto(viewer, c, stats)).ToList();

		// Teams and projects of the user whose channel was never opened: listed so the web can open (create) them.
		var teamsWithChannel = channels.Where(c => c.TeamId != null).Select(c => c.TeamId!.Value).ToHashSet();
		var missingTeams = viewer.TeamIds.Where(t => !teamsWithChannel.Contains(t)).ToList();
		if (missingTeams.Count > 0)
		{
			var archivedTeams = await db.Set<Channel>().Where(c => c.TeamId != null && missingTeams.Contains(c.TeamId.Value)).Select(c => c.TeamId!.Value).ToListAsync(cancellationToken);
			result.AddRange(await db.Set<Team>().AsNoTracking().Where(t => missingTeams.Contains(t.Id) && t.IsActive && !archivedTeams.Contains(t.Id))
				.Select(t => new ChannelDto(Guid.Empty, ChannelKinds.Team, t.Name, t.Id, null, false, 0, null, viewer.Has(QuorumPermissions.Muro.Publicar), false))
				.ToListAsync(cancellationToken));
		}
		var projectsWithChannel = channels.Where(c => c.ProjectId != null).Select(c => c.ProjectId!.Value).ToHashSet();
		var missingProjects = viewer.ProjectIds.Where(p => !projectsWithChannel.Contains(p)).ToList();
		if (missingProjects.Count > 0)
		{
			var archivedProjects = await db.Set<Channel>().Where(c => c.ProjectId != null && missingProjects.Contains(c.ProjectId.Value)).Select(c => c.ProjectId!.Value).ToListAsync(cancellationToken);
			result.AddRange(await db.Set<Project>().AsNoTracking()
				.Where(p => missingProjects.Contains(p.Id) && p.Status != ProjectStatus.Closed && !archivedProjects.Contains(p.Id))
				.Select(p => new ChannelDto(Guid.Empty, ChannelKinds.Project, p.Name, null, p.Id, false, 0, null, viewer.Has(QuorumPermissions.Muro.Publicar), false))
				.ToListAsync(cancellationToken));
		}
		return result.OrderBy(c => KindOrder(c.Kind)).ThenBy(c => c.IsArchived).ThenBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
	}

	public async Task<ChannelDto> GetAsync(Guid channelId, CancellationToken cancellationToken = default)
	{
		var viewer = await access.CurrentAsync(cancellationToken);
		var channel = await access.VisibleChannelAsync(viewer, channelId, cancellationToken);
		return await ToDtoAsync(viewer, channel, cancellationToken);
	}

	public async Task<ChannelDto> TeamChannelAsync(Guid teamId, CancellationToken cancellationToken = default)
	{
		var viewer = await access.CurrentAsync(cancellationToken);
		if (!await db.Set<Team>().AnyAsync(t => t.Id == teamId, cancellationToken))
			throw new NotFoundException("El equipo no existe.", ErrorCodes.Wall.TeamOrProjectNotFound);
		if (!ChannelRules.CanSee(viewer, ChannelKind.Team, teamId, null))
			throw new ForbiddenException("No sos parte de este equipo.", ErrorCodes.Wall.ChannelNotVisible);
		var channel = await ResolveForSystemAsync(ChannelKind.Team, teamId, null, cancellationToken);
		return await ToDtoAsync(viewer, channel, cancellationToken);
	}

	public async Task<ChannelDto> ProjectChannelAsync(Guid projectId, CancellationToken cancellationToken = default)
	{
		var viewer = await access.CurrentAsync(cancellationToken);
		if (!await db.Set<Project>().AnyAsync(p => p.Id == projectId, cancellationToken))
			throw new NotFoundException("El proyecto no existe.", ErrorCodes.Wall.TeamOrProjectNotFound);
		if (!ChannelRules.CanSee(viewer, ChannelKind.Project, null, projectId))
			throw new ForbiddenException("No participás de este proyecto.", ErrorCodes.Wall.ChannelNotVisible);
		var channel = await ResolveForSystemAsync(ChannelKind.Project, null, projectId, cancellationToken);
		return await ToDtoAsync(viewer, channel, cancellationToken);
	}

	public async Task<Channel> ResolveForSystemAsync(ChannelKind kind, Guid? teamId, Guid? projectId, CancellationToken cancellationToken = default)
	{
		switch (kind)
		{
			case ChannelKind.General or ChannelKind.Announcements:
				var existing = await db.Set<Channel>().Include(c => c.Team).Include(c => c.Project).OrderBy(c => c.CreatedAt)
					.FirstOrDefaultAsync(c => c.Kind == kind, cancellationToken);
				if (existing is not null)
					return existing;
				var seeded = new Channel { Kind = kind, Name = kind == ChannelKind.General ? "General" : "Anuncios" };
				db.Add(seeded);
				await db.SaveChangesAsync(cancellationToken);
				return seeded;
			case ChannelKind.Team:
				var teamKey = teamId ?? throw new ValidationRuleException("Falta el equipo del canal.", ErrorCodes.Wall.TeamOrProjectNotFound);
				return await GetOrCreateAsync(c => c.TeamId == teamKey, async () =>
				{
					var team = await db.Set<Team>().AsNoTracking().FirstOrDefaultAsync(t => t.Id == teamKey, cancellationToken)
						?? throw new NotFoundException("El equipo no existe.", ErrorCodes.Wall.TeamOrProjectNotFound);
					return new Channel { Kind = ChannelKind.Team, Name = Truncate(team.Name), TeamId = teamKey };
				}, cancellationToken);
			case ChannelKind.Project:
				var projectKey = projectId ?? throw new ValidationRuleException("Falta el proyecto del canal.", ErrorCodes.Wall.TeamOrProjectNotFound);
				return await GetOrCreateAsync(c => c.ProjectId == projectKey, async () =>
				{
					var project = await db.Set<Project>().AsNoTracking().FirstOrDefaultAsync(p => p.Id == projectKey, cancellationToken)
						?? throw new NotFoundException("El proyecto no existe.", ErrorCodes.Wall.TeamOrProjectNotFound);
					return new Channel { Kind = ChannelKind.Project, Name = Truncate(project.Name), ProjectId = projectKey };
				}, cancellationToken);
			default:
				throw new ValidationRuleException("Tipo de canal desconocido.");
		}
	}

	public async Task MarkReadAsync(Guid channelId, CancellationToken cancellationToken = default)
	{
		var viewer = await access.CurrentAsync(cancellationToken);
		await access.VisibleChannelAsync(viewer, channelId, cancellationToken);
		var now = clock.GetUtcNow();
		var state = await db.Set<ChannelReadState>().FirstOrDefaultAsync(r => r.ChannelId == channelId && r.UserId == viewer.UserId, cancellationToken);
		if (state is null)
			db.Add(new ChannelReadState { ChannelId = channelId, UserId = viewer.UserId, LastReadAt = now });
		else
			state.LastReadAt = now;
		try
		{
			await db.SaveChangesAsync(cancellationToken);
		}
		catch (DbUpdateException)
		{
			// Two tabs marked the channel at the same time: the other one already saved it.
			db.ChangeTracker.Clear();
		}
	}

	public async Task<ChannelDto> SetArchivedAsync(Guid channelId, bool archived, CancellationToken cancellationToken = default)
	{
		var viewer = await access.CurrentAsync(cancellationToken);
		var channel = await access.VisibleChannelAsync(viewer, channelId, cancellationToken);
		if (channel.Kind is ChannelKind.General or ChannelKind.Announcements)
			throw new QuorumException(ErrorCodes.Wall.CannotArchiveDefaultChannel, "General y Anuncios no se pueden archivar.");
		if (!ChannelRules.CanArchive(viewer, channel.Kind))
			throw new ForbiddenException();
		if (channel.IsArchived != archived)
		{
			channel.IsArchived = archived;
			await db.SaveChangesAsync(cancellationToken);
			await audit.LogAsync(archived ? WallAuditActions.ChannelArchived : WallAuditActions.ChannelRestored, nameof(Channel), channel.Id.ToString(), new { channel.Name }, cancellationToken);
		}
		return await ToDtoAsync(viewer, channel, cancellationToken);
	}

	public async Task<ChannelMembersDto> MembersAsync(Guid channelId, int take, CancellationToken cancellationToken = default)
	{
		var viewer = await access.CurrentAsync(cancellationToken);
		var channel = await access.VisibleChannelAsync(viewer, channelId, cancellationToken);
		var audience = access.Audience(channel).AsNoTracking();
		var total = await audience.CountAsync(cancellationToken);
		var members = await audience.OrderBy(u => u.DisplayName).Take(Math.Clamp(take, 1, 200))
			.Select(u => new { u.Id, u.DisplayName, u.UserName }).ToListAsync(cancellationToken);
		return new ChannelMembersDto(total, members.Select(m => new ChannelMemberDto(m.Id, m.DisplayName, m.UserName, ChannelRules.Initials(m.DisplayName))).ToList());
	}

	public async Task<IReadOnlyList<MentionCandidateDto>> MentionCandidatesAsync(Guid? channelId, string? search, CancellationToken cancellationToken = default)
	{
		var viewer = await access.CurrentAsync(cancellationToken);
		IQueryable<User> users;
		if (channelId is { } id)
			users = access.Audience(await access.VisibleChannelAsync(viewer, id, cancellationToken));
		else
			users = db.Set<User>().Where(u => u.IsActive);
		if (PagingExtensions.LikePattern(search) is { } like)
			users = users.Where(u => EF.Functions.ILike(u.UserName, like) || EF.Functions.ILike(u.DisplayName, like));
		var list = await users.AsNoTracking().OrderBy(u => u.DisplayName).Take(8).Select(u => new { u.Id, u.UserName, u.DisplayName }).ToListAsync(cancellationToken);
		return list.Select(u => new MentionCandidateDto(u.Id, u.UserName, u.DisplayName, ChannelRules.Initials(u.DisplayName))).ToList();
	}

	private async Task<Channel> GetOrCreateAsync(System.Linq.Expressions.Expression<Func<Channel, bool>> match, Func<Task<Channel>> create, CancellationToken cancellationToken)
	{
		var existing = await db.Set<Channel>().Include(c => c.Team).Include(c => c.Project).FirstOrDefaultAsync(match, cancellationToken);
		if (existing is not null)
			return existing;
		var channel = await create();
		db.Add(channel);
		try
		{
			await db.SaveChangesAsync(cancellationToken);
			return channel;
		}
		catch (DbUpdateException)
		{
			// Created at the same time by another request (unique index on TeamId / ProjectId).
			db.Entry(channel).State = EntityState.Detached;
			return await db.Set<Channel>().Include(c => c.Team).Include(c => c.Project).FirstAsync(match, cancellationToken);
		}
	}

	private sealed record ChannelRow(Guid Id, ChannelKind Kind, string Name, Guid? TeamId, Guid? ProjectId, bool IsArchived);

	private sealed record ChannelStats(int Unread, DateTimeOffset? LastPostAt);

	private async Task<ChannelDto> ToDtoAsync(WallViewer viewer, Channel channel, CancellationToken cancellationToken)
	{
		var row = new ChannelRow(channel.Id, channel.Kind, channel.Team?.Name ?? channel.Project?.Name ?? channel.Name, channel.TeamId, channel.ProjectId, channel.IsArchived);
		return ToDto(viewer, row, await StatsAsync(viewer, [channel.Id], cancellationToken));
	}

	private static ChannelDto ToDto(WallViewer viewer, ChannelRow c, IReadOnlyDictionary<Guid, ChannelStats> stats)
	{
		var s = stats.GetValueOrDefault(c.Id) ?? new ChannelStats(0, null);
		return new ChannelDto(c.Id, c.Kind.ToString(), c.Name, c.TeamId, c.ProjectId, c.IsArchived, s.Unread, s.LastPostAt,
			ChannelRules.CanPost(viewer, c.Kind, c.IsArchived), ChannelRules.CanArchive(viewer, c.Kind));
	}

	/// <summary>
	/// Unread posts per channel: posts of others after the last read mark (or, if the user never opened the channel, after the user was
	/// created) and the date of the last post.
	/// </summary>
	private async Task<IReadOnlyDictionary<Guid, ChannelStats>> StatsAsync(WallViewer viewer, List<Guid> channelIds, CancellationToken cancellationToken)
	{
		if (channelIds.Count == 0)
			return new Dictionary<Guid, ChannelStats>();
		var me = viewer.UserId;
		var since = await db.Set<User>().Where(u => u.Id == me).Select(u => u.CreatedAt).FirstOrDefaultAsync(cancellationToken);
		var posts = db.Set<Post>().AsNoTracking().Where(p => channelIds.Contains(p.ChannelId) && p.DeletedAt == null);
		var last = await posts.GroupBy(p => p.ChannelId).Select(g => new { g.Key, Last = g.Max(p => p.CreatedAt) }).ToDictionaryAsync(x => x.Key, x => x.Last, cancellationToken);
		var unread = await posts
			.Where(p => p.AuthorUserId != me)
			.Where(p => p.CreatedAt > (db.Set<ChannelReadState>().Where(r => r.ChannelId == p.ChannelId && r.UserId == me).Select(r => (DateTimeOffset?)r.LastReadAt).FirstOrDefault() ?? since))
			.GroupBy(p => p.ChannelId).Select(g => new { g.Key, Count = g.Count() })
			.ToDictionaryAsync(x => x.Key, x => x.Count, cancellationToken);
		return channelIds.ToDictionary(id => id, id => new ChannelStats(unread.GetValueOrDefault(id), last.TryGetValue(id, out var l) ? l : null));
	}

	private static int KindOrder(string kind) => kind switch
	{
		ChannelKinds.General => 0,
		ChannelKinds.Announcements => 1,
		ChannelKinds.Team => 2,
		_ => 3,
	};

	private static string Truncate(string name) => name.Length <= 150 ? name : name[..150];
}

/// <summary>Audit actions of the wall.</summary>
public static class WallAuditActions
{
	public const string ChannelArchived = "wall.channelArchived";
	public const string ChannelRestored = "wall.channelRestored";
	public const string PostDeletedByModerator = "wall.postDeletedByModerator";
	public const string CommentDeletedByModerator = "wall.commentDeletedByModerator";
}
