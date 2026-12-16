using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Quorum.Contracts.Errores;
using Quorum.Contracts.Tableros;
using Quorum.Model.Personas;
using Quorum.Model.Proyectos;
using Quorum.Model.Tableros;
using Quorum.Services.Tableros.Providers;

namespace Quorum.Services.Tableros;

/// <summary>One sync at a time per connection inside the server process (worker and "Sync now" do not overlap).</summary>
public sealed class BoardSyncLock
{
	private readonly ConcurrentDictionary<Guid, byte> _running = new();

	public bool TryEnter(Guid connectionId) => _running.TryAdd(connectionId, 0);

	public void Exit(Guid connectionId) => _running.TryRemove(connectionId, out _);

	public bool IsRunning(Guid connectionId) => _running.ContainsKey(connectionId);
}

/// <summary>Incremental sync of a connection: work items of every link changed since the last change seen, plus scope check.</summary>
public interface IBoardSyncService
{
	/// <summary>Syncs the connection and returns the run. Throws boards.syncInProgress if another sync of it is running.</summary>
	Task<SyncRunDto> SyncAsync(Guid connectionId, string trigger, CancellationToken cancellationToken = default);

	/// <summary>Syncs every active connection (worker). Returns how many runs succeeded.</summary>
	Task<int> SyncAllAsync(CancellationToken cancellationToken = default);
}

public sealed class BoardSyncService(
	QuorumDbContext db,
	IBoardProviderResolver providers,
	BoardSyncLock syncLock,
	TimeProvider clock,
	ILogger<BoardSyncService> logger) : IBoardSyncService
{
	public const string WorkerTrigger = "Worker";

	/// <summary>A run still "Running" after this long was cut by a restart.</summary>
	public static readonly TimeSpan StaleRun = TimeSpan.FromHours(2);

	public async Task<SyncRunDto> SyncAsync(Guid connectionId, string trigger, CancellationToken cancellationToken = default)
	{
		var connection = await db.Set<BoardConnection>().FirstOrDefaultAsync(c => c.Id == connectionId, cancellationToken) ?? throw new NotFoundException();
		if (!connection.IsActive)
			throw new QuorumException(ErrorCodes.Boards.ConnectionInactive, "La conexión está desactivada.", 409);
		if (!syncLock.TryEnter(connectionId))
			throw new QuorumException(ErrorCodes.Boards.SyncInProgress, "Ya hay una sincronización en curso para esta conexión.", 409);
		try
		{
			var run = await RunAsync(connection, trigger, cancellationToken);
			return new SyncRunDto(run.Id, run.StartedAt, run.FinishedAt, run.Status.ToString(), run.ItemsUpserted, run.ItemsDeactivated, run.Trigger, run.ErrorCode, run.Error);
		}
		finally
		{
			syncLock.Exit(connectionId);
		}
	}

	public async Task<int> SyncAllAsync(CancellationToken cancellationToken = default)
	{
		await CloseStaleRunsAsync(cancellationToken);
		var ids = await db.Set<BoardConnection>().Where(c => c.IsActive).OrderBy(c => c.Name).Select(c => c.Id).ToListAsync(cancellationToken);
		var ok = 0;
		foreach (var id in ids)
		{
			if (!syncLock.TryEnter(id))
				continue;
			try
			{
				db.ChangeTracker.Clear();
				var connection = await db.Set<BoardConnection>().FirstOrDefaultAsync(c => c.Id == id && c.IsActive, cancellationToken);
				if (connection is not null && (await RunAsync(connection, WorkerTrigger, cancellationToken)).Status == SyncStatus.Succeeded)
					ok++;
			}
			finally
			{
				syncLock.Exit(id);
			}
		}
		return ok;
	}

	private async Task CloseStaleRunsAsync(CancellationToken cancellationToken)
	{
		var limit = clock.GetUtcNow() - StaleRun;
		await db.Set<SyncRun>().Where(r => r.Status == SyncStatus.Running && r.StartedAt < limit).ExecuteUpdateAsync(s => s
			.SetProperty(r => r.Status, SyncStatus.Failed)
			.SetProperty(r => r.ErrorCode, ErrorCodes.Boards.RemoteError)
			.SetProperty(r => r.Error, "La sincronización se interrumpió (reinicio del servidor)."), cancellationToken);
	}

	private async Task<SyncRun> RunAsync(BoardConnection connection, string trigger, CancellationToken cancellationToken)
	{
		var run = new SyncRun { ConnectionId = connection.Id, StartedAt = clock.GetUtcNow(), Status = SyncStatus.Running, Trigger = Truncate(trigger, 100) };
		db.Add(run);
		await db.SaveChangesAsync(cancellationToken);

		var errors = new List<(string Code, string Message)>();
		try
		{
			var credentials = providers.Credentials(connection);
			var provider = providers.Get(connection.Provider);
			var people = await PeopleMapAsync(connection.Provider, cancellationToken);
			var links = await db.Set<ProjectBoardLink>().AsNoTracking().Where(l => l.BoardConnectionId == connection.Id).OrderBy(l => l.CreatedAt).ToListAsync(cancellationToken);
			foreach (var link in links)
			{
				try
				{
					var (upserted, deactivated) = await SyncLinkAsync(connection, link, provider, credentials, people, cancellationToken);
					run.ItemsUpserted += upserted;
					run.ItemsDeactivated += deactivated;
				}
				catch (BoardProviderException ex)
				{
					// A failing link does not stop the others; an authentication failure fails them all, so it stops here.
					logger.LogWarning(ex, "Sync of link {Link} ({Connection}) failed: {Kind} {Status}", link.Id, connection.Id, ex.Kind, ex.StatusCode);
					errors.Add((ex.Code, $"{link.ExternalProjectName ?? link.ExternalProjectId}: {ex.Message}"));
					db.ChangeTracker.Clear();
					if (ex.Kind == BoardErrorKind.Authentication)
						break;
				}
			}
		}
		catch (QuorumException ex)
		{
			errors.Add((ex.Code, ex.Message));
		}
		catch (Exception ex) when (ex is not OperationCanceledException)
		{
			logger.LogError(ex, "Sync of connection {Connection} failed", connection.Id);
			errors.Add((ErrorCodes.Boards.RemoteError, ex.Message));
		}

		// The change tracker may have been cleared: the run and the connection are updated on fresh copies.
		db.ChangeTracker.Clear();
		var finished = clock.GetUtcNow();
		var status = errors.Count == 0 ? SyncStatus.Succeeded : SyncStatus.Failed;
		var code = errors.Count == 0 ? null : errors[0].Code;
		var message = errors.Count == 0 ? null : Truncate(string.Join(" | ", errors.Select(e => e.Message)), 2000);
		await db.Set<SyncRun>().Where(r => r.Id == run.Id).ExecuteUpdateAsync(s => s
			.SetProperty(r => r.Status, status)
			.SetProperty(r => r.FinishedAt, finished)
			.SetProperty(r => r.ItemsUpserted, run.ItemsUpserted)
			.SetProperty(r => r.ItemsDeactivated, run.ItemsDeactivated)
			.SetProperty(r => r.ErrorCode, code)
			.SetProperty(r => r.Error, message), CancellationToken.None);
		await db.Set<BoardConnection>().Where(c => c.Id == connection.Id).ExecuteUpdateAsync(s => s
			.SetProperty(c => c.LastSyncAt, finished)
			.SetProperty(c => c.LastSyncStatus, status)
			.SetProperty(c => c.LastSyncErrorCode, code)
			.SetProperty(c => c.LastSyncError, message), CancellationToken.None);
		run.Status = status;
		run.FinishedAt = finished;
		run.ErrorCode = code;
		run.Error = message;
		logger.LogInformation("Sync of connection {Connection}: {Status}, {Upserted} upserted, {Deactivated} deactivated", connection.Id, status, run.ItemsUpserted, run.ItemsDeactivated);
		return run;
	}

	private async Task<(int Upserted, int Deactivated)> SyncLinkAsync(BoardConnection connection, ProjectBoardLink link, IBoardProvider provider,
		BoardCredentials credentials, PeopleMap people, CancellationToken cancellationToken)
	{
		var scope = new BoardLinkScope(link.ExternalProjectId, link.ExternalProjectName, link.Filter, link.ImportClosedDays);
		var changedSince = await db.Set<WorkItem>().Where(w => w.ProjectBoardLinkId == link.Id).MaxAsync(w => w.ExternalChangedAt, cancellationToken);
		var remote = await provider.GetWorkItemsAsync(credentials, scope, changedSince, cancellationToken);

		var source = connection.Provider == BoardProvider.Jira ? WorkItemSource.Jira : WorkItemSource.AzureDevOps;
		var remoteIds = remote.Select(r => r.ExternalId).Distinct().ToList();
		var existing = await db.Set<WorkItem>()
			.Where(w => w.ProjectId == link.ProjectId && w.BoardConnectionId == connection.Id && w.ExternalId != null && remoteIds.Contains(w.ExternalId))
			.ToDictionaryAsync(w => w.ExternalId!, StringComparer.Ordinal, cancellationToken);
		var upserted = 0;
		foreach (var item in remote.GroupBy(r => r.ExternalId).Select(g => g.Last()))
		{
			if (!existing.TryGetValue(item.ExternalId, out var entity))
			{
				entity = new WorkItem { ProjectId = link.ProjectId, BoardConnectionId = connection.Id, Source = source, ExternalId = item.ExternalId };
				db.Add(entity);
			}
			Apply(entity, item, link.Id, people);
			upserted++;
		}
		await db.SaveChangesAsync(cancellationToken);

		// Items of the link that are no longer in the scope (deleted, moved, closed long ago): inactive.
		var inScope = await provider.GetScopeIdsAsync(credentials, scope, cancellationToken);
		var now = clock.GetUtcNow();
		var gone = await db.Set<WorkItem>().Where(w => w.ProjectBoardLinkId == link.Id && w.IsActive).ToListAsync(cancellationToken);
		var deactivated = 0;
		foreach (var item in gone.Where(w => w.ExternalId is null || !inScope.Contains(w.ExternalId)))
		{
			item.IsActive = false;
			item.ClosedAt ??= now;
			deactivated++;
		}
		await db.SaveChangesAsync(cancellationToken);
		return (upserted, deactivated);
	}

	internal static void Apply(WorkItem entity, RemoteWorkItem item, Guid linkId, PeopleMap people)
	{
		entity.ProjectBoardLinkId = linkId;
		entity.ExternalKey = Truncate(item.ExternalKey, 100);
		entity.Url = Truncate(item.Url, 1000);
		entity.Title = Truncate(item.Title, 500) ?? item.ExternalId;
		entity.Type = Truncate(item.Type, 100);
		entity.State = Truncate(item.State, 100);
		entity.StateCategory = item.StateCategory;
		entity.AssigneeName = Truncate(item.AssigneeName, 200);
		entity.AssigneePersonId = people.Find(item.AssigneeId, item.AssigneeEmail);
		entity.SprintName = Truncate(item.SprintName, 200);
		entity.SprintStart = item.SprintStart;
		entity.SprintEnd = item.SprintEnd;
		entity.OriginalEstimateHours = item.OriginalEstimateHours;
		entity.RemainingHours = item.RemainingHours;
		entity.CompletedHours = item.CompletedHours;
		entity.StoryPoints = item.StoryPoints;
		entity.Priority = Truncate(item.Priority, 50);
		entity.ParentExternalId = Truncate(item.ParentExternalId, 100);
		entity.ExternalChangedAt = item.ChangedAt;
		entity.ClosedAt = item.StateCategory == StateCategory.Done ? item.ClosedAt ?? item.ChangedAt : null;
		entity.IsActive = !item.IsRemoved;
	}

	private async Task<PeopleMap> PeopleMapAsync(BoardProvider provider, CancellationToken cancellationToken)
	{
		var external = provider == BoardProvider.Jira ? ExternalProvider.Jira : ExternalProvider.AzureDevOps;
		var accounts = await db.Set<PersonExternalAccount>().AsNoTracking().Where(a => a.Provider == external)
			.Select(a => new { a.PersonId, a.ExternalId, a.Email }).ToListAsync(cancellationToken);
		var emails = await db.Set<Person>().AsNoTracking().Where(p => p.IsActive && p.Email != "")
			.Select(p => new { p.Id, p.Email }).ToListAsync(cancellationToken);
		var map = new PeopleMap();
		foreach (var p in emails)
			map.AddPersonEmail(p.Email, p.Id);
		foreach (var a in accounts)
			map.AddAccount(a.ExternalId, a.Email, a.PersonId);
		return map;
	}

	private static string? Truncate(string? value, int max) => value is null || value.Length <= max ? value : value[..max];
}

/// <summary>
/// Assignee to Person: first the external account (PersonExternalAccount by external id, then by its email), and as a last resort the
/// e-mail of the person.
/// </summary>
public sealed class PeopleMap
{
	private readonly Dictionary<string, Guid> _byExternalId = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<string, Guid> _byAccountEmail = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<string, Guid> _byPersonEmail = new(StringComparer.OrdinalIgnoreCase);

	public void AddAccount(string? externalId, string? email, Guid personId)
	{
		if (!string.IsNullOrWhiteSpace(externalId))
			_byExternalId[externalId.Trim()] = personId;
		if (!string.IsNullOrWhiteSpace(email))
			_byAccountEmail[email.Trim()] = personId;
	}

	public void AddPersonEmail(string email, Guid personId)
	{
		if (!string.IsNullOrWhiteSpace(email))
			_byPersonEmail.TryAdd(email.Trim(), personId);
	}

	public Guid? Find(string? externalId, string? email)
	{
		if (!string.IsNullOrWhiteSpace(externalId) && _byExternalId.TryGetValue(externalId.Trim(), out var byId))
			return byId;
		if (string.IsNullOrWhiteSpace(email))
			return null;
		var e = email.Trim();
		if (_byAccountEmail.TryGetValue(e, out var byAccount))
			return byAccount;
		// Azure DevOps sometimes sends the external id as uniqueName (an e-mail): it is also tried as an account id.
		if (_byExternalId.TryGetValue(e, out var byUniqueName))
			return byUniqueName;
		return _byPersonEmail.TryGetValue(e, out var byPerson) ? byPerson : null;
	}
}
