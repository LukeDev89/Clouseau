using Microsoft.Extensions.Logging;
using Quorum.Model.TimeTracking;
using Quorum.Model.Boards;
using Quorum.Services.Boards.Providers;

namespace Quorum.Services.Boards;

/// <summary>
/// Implementation of <see cref="IExternalHoursPublisher"/> (TimeTracking calls it). When the connection of the work item has PushHoursBack, publishes
/// the hours of the time entry: Jira as a worklog (created or updated), Azure DevOps adding to CompletedWork and subtracting from RemainingWork
/// (never below zero). What was published is kept in <see cref="PublishedWorklog"/> so it can be withdrawn later, even after the entry is deleted.
/// Of the TimeEntry it only writes ExternalWorklogId and ExternalSyncedAt. Provider failures are logged and kept, never thrown.
/// </summary>
public sealed class ExternalHoursPublisher(
	QuorumDbContext db,
	IBoardProviderResolver providers,
	TimeProvider clock,
	ILogger<ExternalHoursPublisher> logger) : IExternalHoursPublisher
{
	public async Task PublishAsync(Guid timeEntryId, CancellationToken cancellationToken = default)
	{
		var entry = await db.Set<TimeEntry>().AsNoTracking().FirstOrDefaultAsync(e => e.Id == timeEntryId, cancellationToken);
		var record = await db.Set<PublishedWorklog>().FirstOrDefaultAsync(p => p.TimeEntryId == timeEntryId, cancellationToken);
		if (entry is null)
		{
			if (record is not null)
				await WithdrawAsync(timeEntryId, cancellationToken);
			return;
		}

		var item = entry.WorkItemId is { } workItemId ? await db.Set<WorkItem>().AsNoTracking().FirstOrDefaultAsync(w => w.Id == workItemId, cancellationToken) : null;
		var connection = item?.BoardConnectionId is { } connectionId
			? await db.Set<BoardConnection>().AsNoTracking().FirstOrDefaultAsync(c => c.Id == connectionId, cancellationToken)
			: null;
		var publishable = item is { Source: not WorkItemSource.Internal, ExternalId: not null } && connection is { IsActive: true, PushHoursBack: true };

		// Moved to another item (or to one that is not published): what was published goes away first.
		if (record is not null && (!publishable || record.WorkItemId != item!.Id))
		{
			if (!await WithdrawAsync(record, cancellationToken))
				return;
			record = null;
		}
		if (!publishable)
			return;

		var published = record is { PublishedAt: not null };
		if (published && connection!.Provider == BoardProvider.AzureDevOps && record!.Hours == entry.Hours)
			return;

		record ??= db.Add(new PublishedWorklog { TimeEntryId = entry.Id, WorkItemId = item!.Id, ConnectionId = connection!.Id, Provider = connection.Provider }).Entity;
		var push = new WorklogPush(item!.ExternalId!, item.ExternalKey, entry.Date, entry.Hours, entry.Comment,
			published ? record.ExternalWorklogId : null,
			published ? record.Hours : 0,
			published ? record.RemainingSubtracted : 0);
		record.Attempts++;
		try
		{
			var result = await providers.Get(connection!.Provider).PushWorklogAsync(providers.Credentials(connection), push, cancellationToken);
			var now = clock.GetUtcNow();
			record.Hours = entry.Hours;
			record.RemainingSubtracted = result.RemainingSubtracted;
			record.ExternalWorklogId = result.WorklogId;
			record.PublishedAt = now;
			record.LastError = null;
			await db.SaveChangesAsync(cancellationToken);
			await MarkEntryAsync(entry.Id, result.WorklogId, now, cancellationToken);
		}
		catch (Exception ex) when (ex is BoardProviderException or QuorumException)
		{
			logger.LogWarning(ex, "Hours of time entry {Entry} could not be published to {Provider}", entry.Id, connection!.Provider);
			record.LastError = Truncate(ex.Message);
			await db.SaveChangesAsync(cancellationToken);
		}
	}

	public async Task WithdrawAsync(Guid timeEntryId, CancellationToken cancellationToken = default)
	{
		var record = await db.Set<PublishedWorklog>().FirstOrDefaultAsync(p => p.TimeEntryId == timeEntryId, cancellationToken);
		if (record is not null)
			await WithdrawAsync(record, cancellationToken);
	}

	/// <summary>Withdraws from the board and removes the record. False if the board failed (the record stays with the error).</summary>
	private async Task<bool> WithdrawAsync(PublishedWorklog record, CancellationToken cancellationToken)
	{
		var item = await db.Set<WorkItem>().AsNoTracking().FirstOrDefaultAsync(w => w.Id == record.WorkItemId, cancellationToken);
		var connection = await db.Set<BoardConnection>().AsNoTracking().FirstOrDefaultAsync(c => c.Id == record.ConnectionId, cancellationToken);
		if (record.PublishedAt is not null && item?.ExternalId is not null && connection is { IsActive: true })
		{
			try
			{
				await providers.Get(connection.Provider).RemoveWorklogAsync(providers.Credentials(connection),
					new WorklogRemoval(item.ExternalId, item.ExternalKey, record.ExternalWorklogId, record.Hours, record.RemainingSubtracted), cancellationToken);
			}
			catch (Exception ex) when (ex is BoardProviderException or QuorumException)
			{
				logger.LogWarning(ex, "Hours of time entry {Entry} could not be withdrawn from {Provider}", record.TimeEntryId, connection.Provider);
				record.Attempts++;
				record.LastError = Truncate(ex.Message);
				await db.SaveChangesAsync(cancellationToken);
				return false;
			}
		}
		db.Remove(record);
		await db.SaveChangesAsync(cancellationToken);
		await MarkEntryAsync(record.TimeEntryId, null, null, cancellationToken);
		return true;
	}

	/// <summary>Only these two TimeEntry columns are written (the entry belongs to TimeTracking).</summary>
	private Task MarkEntryAsync(Guid timeEntryId, string? worklogId, DateTimeOffset? syncedAt, CancellationToken cancellationToken) =>
		db.Set<TimeEntry>().Where(e => e.Id == timeEntryId).ExecuteUpdateAsync(s => s
			.SetProperty(e => e.ExternalWorklogId, worklogId)
			.SetProperty(e => e.ExternalSyncedAt, syncedAt), cancellationToken);

	private static string Truncate(string value) => value.Length <= 2000 ? value : value[..2000];
}
