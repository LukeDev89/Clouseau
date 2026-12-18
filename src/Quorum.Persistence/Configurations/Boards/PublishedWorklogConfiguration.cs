using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Boards;

namespace Quorum.Persistence.Configurations.Boards;

public sealed class PublishedWorklogConfiguration : IEntityTypeConfiguration<PublishedWorklog>
{
	public void Configure(EntityTypeBuilder<PublishedWorklog> b)
	{
		b.ToTable("PublishedWorklogs");
		b.HasKey(x => x.Id);
		b.Property(x => x.ExternalWorklogId).HasMaxLength(100);
		b.Property(x => x.Hours).HasPrecision(8, 2);
		b.Property(x => x.RemainingSubtracted).HasPrecision(8, 2);
		b.Property(x => x.LastError).HasMaxLength(2000);
		b.HasIndex(x => x.TimeEntryId).IsUnique();
		b.HasIndex(x => x.WorkItemId);
	}
}
