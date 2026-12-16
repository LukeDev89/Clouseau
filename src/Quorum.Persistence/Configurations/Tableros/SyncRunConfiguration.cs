using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Tableros;

namespace Quorum.Persistence.Configurations.Tableros;

public sealed class SyncRunConfiguration : IEntityTypeConfiguration<SyncRun>
{
	public void Configure(EntityTypeBuilder<SyncRun> b)
	{
		b.ToTable("SyncRuns");
		b.HasKey(x => x.Id);
		b.Property(x => x.Error).HasMaxLength(4000);
		b.Property(x => x.Trigger).HasMaxLength(100);
		b.Property(x => x.ErrorCode).HasMaxLength(100);
		b.HasOne(x => x.Connection).WithMany(p => p.Runs).HasForeignKey(x => x.ConnectionId).OnDelete(DeleteBehavior.Cascade);
		b.HasIndex(x => new { x.ConnectionId, x.StartedAt });
	}
}
