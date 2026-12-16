using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Personas;

namespace Quorum.Persistence.Configurations.Personas;

public sealed class SeniorityConfiguration : IEntityTypeConfiguration<Seniority>
{
	public void Configure(EntityTypeBuilder<Seniority> b)
	{
		b.ToTable("Seniorities");
		b.HasKey(x => x.Id);
		b.Property(x => x.Name).HasMaxLength(100).IsRequired();
		b.HasIndex(x => x.Name).IsUnique();
	}
}
