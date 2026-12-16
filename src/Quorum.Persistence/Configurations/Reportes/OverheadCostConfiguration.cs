using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Proyectos;
using Quorum.Model.Reportes;

namespace Quorum.Persistence.Configurations.Reportes;

public sealed class OverheadCostConfiguration : IEntityTypeConfiguration<OverheadCost>
{
	public void Configure(EntityTypeBuilder<OverheadCost> b)
	{
		b.ToTable("OverheadCosts");
		b.HasKey(x => x.Id);
		b.Property(x => x.Category).HasMaxLength(100).IsRequired();
		b.Property(x => x.Description).HasMaxLength(500);
		b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
		b.HasOne(x => x.Project).WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
		b.HasIndex(x => x.Month);
		b.HasIndex(x => x.ProjectId);
	}
}
