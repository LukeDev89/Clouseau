using Microsoft.EntityFrameworkCore;
using Quorum.Model.Tableros;

namespace Quorum.Persistence.Context;

public partial class QuorumDbContext
{
	public DbSet<BoardConnection> BoardConnections => Set<BoardConnection>();
	public DbSet<SyncRun> SyncRuns => Set<SyncRun>();
	public DbSet<WorkItem> WorkItems => Set<WorkItem>();
	public DbSet<ActivityType> ActivityTypes => Set<ActivityType>();
	public DbSet<PublishedWorklog> PublishedWorklogs => Set<PublishedWorklog>();
}
