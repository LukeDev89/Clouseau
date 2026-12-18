using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging;
using Quorum.Contracts.Common;
using Quorum.Contracts.Errors;
using Quorum.Contracts.Boards;
using Quorum.Model.TimeTracking;
using Quorum.Model.Projects;
using Quorum.Model.Boards;
using Quorum.Services.Security;
using Quorum.Services.Boards.Providers;

namespace Quorum.Services.Boards;

/// <summary>Encrypts board tokens with DataProtection (purpose "Quorum.Boards").</summary>
public interface IBoardTokenProtector
{
	string Protect(string token);

	/// <summary>Null if there is no token or it cannot be decrypted (DataProtection keys lost).</summary>
	string? Unprotect(string? protectedToken);
}

public sealed class BoardTokenProtector(IDataProtectionProvider provider) : IBoardTokenProtector
{
	public const string Purpose = "Quorum.Boards";

	private readonly IDataProtector _protector = provider.CreateProtector(Purpose);

	public string Protect(string token) => _protector.Protect(token);

	public string? Unprotect(string? protectedToken)
	{
		if (string.IsNullOrEmpty(protectedToken))
			return null;
		try
		{
			return _protector.Unprotect(protectedToken);
		}
		catch (System.Security.Cryptography.CryptographicException)
		{
			return null;
		}
	}
}

/// <summary>Picks the <see cref="IBoardProvider"/> of a connection and builds its credentials.</summary>
public interface IBoardProviderResolver
{
	IBoardProvider Get(BoardProvider provider);

	/// <summary>Decrypted credentials of a stored connection (throws boards.tokenUnreadable if the token cannot be read).</summary>
	BoardCredentials Credentials(BoardConnection connection);
}

public sealed class BoardProviderResolver(IEnumerable<IBoardProvider> providers, IBoardTokenProtector tokens) : IBoardProviderResolver
{
	public IBoardProvider Get(BoardProvider provider) => providers.FirstOrDefault(p => p.Provider == provider)
		?? throw new InvalidOperationException($"No board provider registered for {provider}.");

	public BoardCredentials Credentials(BoardConnection connection)
	{
		var token = tokens.Unprotect(connection.EncryptedToken)
			?? throw new QuorumException(ErrorCodes.Boards.TokenUnreadable, 409);
		return new BoardCredentials(connection.Provider, connection.BaseUrl, connection.UserEmail, token, connection.SprintField, connection.StoryPointsField);
	}
}

/// <summary>Configuration &gt; Boards: connections of the user's teams (see <see cref="IBoardAccess"/>), test, remote projects and sync history.</summary>
public interface IBoardConnectionService
{
	Task<IReadOnlyList<BoardConnectionDto>> ListAsync(CancellationToken cancellationToken = default);
	Task<BoardConnectionDto> GetAsync(Guid id, CancellationToken cancellationToken = default);
	Task<BoardConnectionDto> CreateAsync(SaveBoardConnectionRequest request, CancellationToken cancellationToken = default);
	Task<BoardConnectionDto> UpdateAsync(Guid id, SaveBoardConnectionRequest request, CancellationToken cancellationToken = default);
	Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
	Task<BoardTestResultDto> TestAsync(TestBoardConnectionRequest request, CancellationToken cancellationToken = default);
	Task<IReadOnlyList<RemoteProjectDto>> RemoteProjectsAsync(Guid id, CancellationToken cancellationToken = default);
	Task<PagedResult<SyncRunDto>> RunsAsync(Guid id, PageQuery query, CancellationToken cancellationToken = default);
}

public sealed class BoardConnectionService(
	QuorumDbContext db,
	IBoardAccess access,
	IBoardTokenProtector tokens,
	IBoardProviderResolver providers,
	IAuditLogger audit,
	ILogger<BoardConnectionService> logger) : IBoardConnectionService
{
	public async Task<IReadOnlyList<BoardConnectionDto>> ListAsync(CancellationToken cancellationToken = default)
	{
		var connections = await (await access.VisibleAsync(db.Set<BoardConnection>().AsNoTracking(), cancellationToken))
			.Include(c => c.Team).OrderBy(c => c.Team!.Name).ThenBy(c => c.Name).ToListAsync(cancellationToken);
		var ids = connections.Select(c => c.Id).ToList();
		var links = await db.Set<ProjectBoardLink>().Where(l => ids.Contains(l.BoardConnectionId)).GroupBy(l => l.BoardConnectionId).Select(g => new { g.Key, Count = g.Count() })
			.ToDictionaryAsync(x => x.Key, x => x.Count, cancellationToken);
		var items = await db.Set<WorkItem>().Where(w => w.BoardConnectionId != null && ids.Contains(w.BoardConnectionId.Value) && w.IsActive).GroupBy(w => w.BoardConnectionId!.Value)
			.Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, cancellationToken);
		var result = new List<BoardConnectionDto>(connections.Count);
		foreach (var c in connections)
			result.Add(ToDto(c, links.GetValueOrDefault(c.Id), items.GetValueOrDefault(c.Id), await access.CanManageAsync(c.TeamId, cancellationToken)));
		return result;
	}

	public async Task<BoardConnectionDto> GetAsync(Guid id, CancellationToken cancellationToken = default)
	{
		await access.EnsureVisibleAsync(id, cancellationToken);
		var c = await db.Set<BoardConnection>().AsNoTracking().Include(x => x.Team).FirstOrDefaultAsync(x => x.Id == id, cancellationToken) ?? throw new NotFoundException();
		return await ToDtoAsync(c, cancellationToken);
	}

	public async Task<BoardConnectionDto> CreateAsync(SaveBoardConnectionRequest request, CancellationToken cancellationToken = default)
	{
		await access.EnsureCanOwnAsync(request.TeamId, cancellationToken);
		await EnsureUniqueNameAsync(request.TeamId, request.Name, null, cancellationToken);
		if (string.IsNullOrWhiteSpace(request.Token))
			throw new ValidationRuleException(ErrorCodes.Boards.TokenRequired);
		var connection = new BoardConnection();
		Apply(connection, request);
		db.Add(connection);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync("Boards.ConnectionCreated", nameof(BoardConnection), connection.Id.ToString(), new { connection.TeamId, connection.Name, Provider = connection.Provider.ToString(), connection.BaseUrl }, cancellationToken);
		return await GetAsync(connection.Id, cancellationToken);
	}

	public async Task<BoardConnectionDto> UpdateAsync(Guid id, SaveBoardConnectionRequest request, CancellationToken cancellationToken = default)
	{
		await access.EnsureManageableAsync(id, cancellationToken);
		var connection = await db.Set<BoardConnection>().FirstOrDefaultAsync(x => x.Id == id, cancellationToken) ?? throw new NotFoundException();
		if (request.TeamId != connection.TeamId)
			await access.EnsureCanOwnAsync(request.TeamId, cancellationToken);
		await EnsureUniqueNameAsync(request.TeamId, request.Name, id, cancellationToken);
		var tokenChanged = !string.IsNullOrWhiteSpace(request.Token);
		Apply(connection, request);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync("Boards.ConnectionUpdated", nameof(BoardConnection), connection.Id.ToString(),
			new { connection.TeamId, connection.Name, Provider = connection.Provider.ToString(), connection.BaseUrl, connection.PushHoursBack, connection.IsActive, TokenChanged = tokenChanged }, cancellationToken);
		return await GetAsync(connection.Id, cancellationToken);
	}

	public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
	{
		await access.EnsureManageableAsync(id, cancellationToken);
		var connection = await db.Set<BoardConnection>().FirstOrDefaultAsync(x => x.Id == id, cancellationToken) ?? throw new NotFoundException();
		await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
		{
			await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
			await BoardItemCleanup.DetachItemsAsync(db, w => w.BoardConnectionId == id, detachConnection: true, cancellationToken);
			await db.Set<ProjectBoardLink>().Where(l => l.BoardConnectionId == id).ExecuteDeleteAsync(cancellationToken);
			await db.Set<BoardConnection>().Where(c => c.Id == id).ExecuteDeleteAsync(cancellationToken);
			await transaction.CommitAsync(cancellationToken);
		});
		await audit.LogAsync("Boards.ConnectionDeleted", nameof(BoardConnection), id.ToString(), new { connection.Name }, cancellationToken);
	}

	public async Task<BoardTestResultDto> TestAsync(TestBoardConnectionRequest request, CancellationToken cancellationToken = default)
	{
		var provider = ParseProvider(request.Provider);
		var token = request.Token?.Trim();
		if (string.IsNullOrEmpty(token) && request.ConnectionId is { } connectionId)
		{
			await access.EnsureManageableAsync(connectionId, cancellationToken);
			var stored = await db.Set<BoardConnection>().AsNoTracking().FirstOrDefaultAsync(c => c.Id == connectionId, cancellationToken) ?? throw new NotFoundException();
			token = tokens.Unprotect(stored.EncryptedToken);
			if (token is null)
				return new BoardTestResultDto(false, null, null, ErrorCodes.Boards.TokenUnreadable, ErrorTexts.Format(ErrorCodes.Boards.TokenUnreadable));
		}
		if (string.IsNullOrEmpty(token))
			return new BoardTestResultDto(false, null, null, ErrorCodes.Boards.TokenRequired, ErrorTexts.Format(ErrorCodes.Boards.TokenRequired));

		var credentials = new BoardCredentials(provider, BoardUrls.Normalize(request.BaseUrl), request.UserEmail?.Trim(), token);
		try
		{
			var result = await providers.Get(provider).TestConnectionAsync(credentials, cancellationToken);
			return new BoardTestResultDto(true, result.AccountName, result.ProjectCount, null, null);
		}
		catch (BoardProviderException ex)
		{
			logger.LogInformation(ex, "Board connection test against {Host} failed: {Kind}", SafeHost(credentials.BaseUrl), ex.Kind);
			return new BoardTestResultDto(false, null, null, ex.Code, ex.Message);
		}
	}

	public async Task<IReadOnlyList<RemoteProjectDto>> RemoteProjectsAsync(Guid id, CancellationToken cancellationToken = default)
	{
		await access.EnsureManageableAsync(id, cancellationToken);
		var connection = await db.Set<BoardConnection>().AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken) ?? throw new NotFoundException();
		var credentials = providers.Credentials(connection);
		try
		{
			var projects = await providers.Get(connection.Provider).GetProjectsAsync(credentials, cancellationToken);
			return projects.Select(p => new RemoteProjectDto(p.Id, p.Name, p.Key)).ToList();
		}
		catch (BoardProviderException ex)
		{
			throw ToQuorum(ex);
		}
	}

	public async Task<PagedResult<SyncRunDto>> RunsAsync(Guid id, PageQuery query, CancellationToken cancellationToken = default)
	{
		await access.EnsureVisibleAsync(id, cancellationToken);
		return await db.Set<SyncRun>().AsNoTracking().Where(r => r.ConnectionId == id).OrderByDescending(r => r.StartedAt)
			.Select(r => new SyncRunDto(r.Id, r.StartedAt, r.FinishedAt, r.Status.ToString(), r.ItemsUpserted, r.ItemsDeactivated, r.Trigger, r.ErrorCode, r.Error))
			.ToPagedResultAsync(query, cancellationToken);
	}

	/// <summary>Remote failure as an API error (502: the board failed, not the user's session).</summary>
	internal static QuorumException ToQuorum(BoardProviderException ex) => new(ex.Code, 502);

	internal static BoardProvider ParseProvider(string? provider) =>
		Enum.TryParse<BoardProvider>(provider, ignoreCase: true, out var p) && Enum.IsDefined(p)
			? p
			: throw new ValidationRuleException(ErrorCodes.Input.InvalidBoardProvider);

	private void Apply(BoardConnection connection, SaveBoardConnectionRequest request)
	{
		connection.TeamId = request.TeamId;
		connection.Name = request.Name.Trim();
		connection.Provider = ParseProvider(request.Provider);
		connection.BaseUrl = BoardUrls.Normalize(request.BaseUrl);
		connection.UserEmail = connection.Provider == BoardProvider.Jira ? request.UserEmail?.Trim() : null;
		connection.SprintField = connection.Provider == BoardProvider.Jira ? Blank(request.SprintField) : null;
		connection.StoryPointsField = connection.Provider == BoardProvider.Jira ? Blank(request.StoryPointsField) : null;
		connection.PushHoursBack = request.PushHoursBack;
		connection.IsActive = request.IsActive;
		if (!string.IsNullOrWhiteSpace(request.Token))
			connection.EncryptedToken = tokens.Protect(request.Token.Trim());
	}

	private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

	/// <summary>Names are unique within a team.</summary>
	private async Task EnsureUniqueNameAsync(Guid? teamId, string name, Guid? exceptId, CancellationToken cancellationToken)
	{
		var normalized = name.Trim().ToLower();
		if (await db.Set<BoardConnection>().AnyAsync(c => c.TeamId == teamId && c.Name.ToLower() == normalized && c.Id != exceptId, cancellationToken))
			throw new QuorumException(ErrorCodes.Boards.ConnectionNameTaken, 409);
	}

	private async Task<BoardConnectionDto> ToDtoAsync(BoardConnection c, CancellationToken cancellationToken)
	{
		var links = await db.Set<ProjectBoardLink>().CountAsync(l => l.BoardConnectionId == c.Id, cancellationToken);
		var items = await db.Set<WorkItem>().CountAsync(w => w.BoardConnectionId == c.Id && w.IsActive, cancellationToken);
		return ToDto(c, links, items, await access.CanManageAsync(c.TeamId, cancellationToken));
	}

	internal static BoardConnectionDto ToDto(BoardConnection c, int links, int items, bool canManage) => new(
		c.Id, c.Name, c.Provider.ToString(), c.BaseUrl, c.UserEmail, !string.IsNullOrEmpty(c.EncryptedToken), c.SprintField, c.StoryPointsField,
		c.PushHoursBack, c.IsActive, c.LastSyncAt, c.LastSyncStatus?.ToString(), c.LastSyncErrorCode, c.LastSyncError, links, items,
		c.TeamId, c.Team?.Name, canManage);

	private static string SafeHost(string url) => Uri.TryCreate(url, UriKind.Absolute, out var u) ? u.Host : "?";
}

/// <summary>Base URL rules of a board.</summary>
public static class BoardUrls
{
	public static string Normalize(string? url) => (url ?? string.Empty).Trim().TrimEnd('/');

	/// <summary>Absolute https URL without query or credentials (http only for loopback, used by tests and local proxies).</summary>
	public static bool IsValid(string? url)
	{
		if (!Uri.TryCreate(Normalize(url), UriKind.Absolute, out var uri))
			return false;
		if (!string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
			return false;
		return uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback);
	}
}

/// <summary>Removing a connection or a link: items without hours are deleted; items with hours stay (inactive and detached) for history.</summary>
internal static class BoardItemCleanup
{
	public static async Task DetachItemsAsync(QuorumDbContext db, System.Linq.Expressions.Expression<Func<WorkItem, bool>> filter, bool detachConnection,
		CancellationToken cancellationToken)
	{
		var used = db.Set<TimeEntry>().Where(e => e.WorkItemId != null).Select(e => e.WorkItemId!.Value);
		await db.Set<WorkItem>().Where(filter).Where(w => !used.Contains(w.Id)).ExecuteDeleteAsync(cancellationToken);
		if (detachConnection)
		{
			await db.Set<WorkItem>().Where(filter).ExecuteUpdateAsync(s => s
				.SetProperty(w => w.IsActive, false)
				.SetProperty(w => w.ProjectBoardLinkId, (Guid?)null)
				.SetProperty(w => w.BoardConnectionId, (Guid?)null), cancellationToken);
		}
		else
		{
			await db.Set<WorkItem>().Where(filter).ExecuteUpdateAsync(s => s
				.SetProperty(w => w.IsActive, false)
				.SetProperty(w => w.ProjectBoardLinkId, (Guid?)null), cancellationToken);
		}
	}
}
