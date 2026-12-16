using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Reportes;

namespace Quorum.Persistence.Configurations.Reportes;

public sealed class RagReportItemConfiguration : IEntityTypeConfiguration<RagReportItem>
{
	public void Configure(EntityTypeBuilder<RagReportItem> b)
	{
		b.ToTable("RagReportItems");
		b.HasKey(x => x.Id);
		b.Property(x => x.Value).HasPrecision(18, 4);
		b.Property(x => x.Comment).HasMaxLength(2000);
		b.HasOne(x => x.RagReport).WithMany(p => p.Items).HasForeignKey(x => x.RagReportId).OnDelete(DeleteBehavior.Cascade);
		b.HasOne(x => x.RagFactor).WithMany().HasForeignKey(x => x.RagFactorId).OnDelete(DeleteBehavior.Restrict);
		b.HasIndex(x => new { x.RagReportId, x.RagFactorId }).IsUnique();
	}
}
