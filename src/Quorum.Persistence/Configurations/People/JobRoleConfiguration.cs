using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.People;

namespace Quorum.Persistence.Configurations.People;

public sealed class JobRoleConfiguration : IEntityTypeConfiguration<JobRole>
{
	public void Configure(EntityTypeBuilder<JobRole> b)
	{
		b.ToTable("JobRoles");
		b.HasKey(x => x.Id);
		b.Property(x => x.Name).HasMaxLength(100).IsRequired();
		b.Property(x => x.Color).HasMaxLength(20);
		b.HasIndex(x => x.Name).IsUnique();
	}
}
