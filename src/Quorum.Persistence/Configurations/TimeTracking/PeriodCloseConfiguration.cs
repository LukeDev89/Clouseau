using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.TimeTracking;
using Quorum.Model.Security;

namespace Quorum.Persistence.Configurations.TimeTracking;

public sealed class PeriodCloseConfiguration : IEntityTypeConfiguration<PeriodClose>
{
	public void Configure(EntityTypeBuilder<PeriodClose> b)
	{
		b.ToTable("PeriodCloses", t => { t.HasCheckConstraint("CK_PeriodCloses_Month", "\"Month\" BETWEEN 1 AND 12"); });
		b.HasKey(x => x.Id);
		b.HasOne(x => x.ClosedBy).WithMany().HasForeignKey(x => x.ClosedById).OnDelete(DeleteBehavior.SetNull);
		b.HasIndex(x => new { x.Year, x.Month }).IsUnique();
	}
}
