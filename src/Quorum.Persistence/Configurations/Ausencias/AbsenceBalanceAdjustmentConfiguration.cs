using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Ausencias;

namespace Quorum.Persistence.Configurations.Ausencias;

public sealed class AbsenceBalanceAdjustmentConfiguration : IEntityTypeConfiguration<AbsenceBalanceAdjustment>
{
	public void Configure(EntityTypeBuilder<AbsenceBalanceAdjustment> b)
	{
		b.ToTable("AbsenceBalanceAdjustments");
		b.HasKey(x => x.Id);
		b.Property(x => x.Days).HasPrecision(6, 2);
		b.Property(x => x.Note).HasMaxLength(500).IsRequired();
		b.HasOne(x => x.AbsenceBalance).WithMany().HasForeignKey(x => x.AbsenceBalanceId).OnDelete(DeleteBehavior.Cascade);
		b.HasIndex(x => x.AbsenceBalanceId);
	}
}
