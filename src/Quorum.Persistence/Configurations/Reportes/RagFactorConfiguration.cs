using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Reportes;

namespace Quorum.Persistence.Configurations.Reportes;

public sealed class RagFactorConfiguration : IEntityTypeConfiguration<RagFactor>
{
	public void Configure(EntityTypeBuilder<RagFactor> b)
	{
		b.ToTable("RagFactors");
		b.HasKey(x => x.Id);
		b.Property(x => x.Name).HasMaxLength(150).IsRequired();
		b.Property(x => x.Description).HasMaxLength(1000);
		b.Property(x => x.AmberThreshold).HasPrecision(10, 4);
		b.Property(x => x.RedThreshold).HasPrecision(10, 4);
		b.Property(x => x.Weight).HasPrecision(6, 2);
		b.HasIndex(x => x.Name).IsUnique();
	}
}
