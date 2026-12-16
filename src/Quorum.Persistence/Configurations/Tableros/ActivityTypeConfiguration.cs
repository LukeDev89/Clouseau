using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Tableros;

namespace Quorum.Persistence.Configurations.Tableros;

public sealed class ActivityTypeConfiguration : IEntityTypeConfiguration<ActivityType>
{
	public void Configure(EntityTypeBuilder<ActivityType> b)
	{
		b.ToTable("ActivityTypes");
		b.HasKey(x => x.Id);
		b.Property(x => x.Name).HasMaxLength(100).IsRequired();
		b.Property(x => x.Color).HasMaxLength(20);
		b.HasIndex(x => x.Name).IsUnique();
	}
}
